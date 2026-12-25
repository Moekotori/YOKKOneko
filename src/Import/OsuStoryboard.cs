using System.Numerics;
using System.Text;
using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.OsuReader;
using static YokkoNeko.Import.OsuStoryCommands;

namespace YokkoNeko.Import;

// A decoder is scoped to one selected difficulty. No sprite, variable or
// command data is retained by the library index or the song preview.
internal sealed class OsuStoryboard(ChartBody body, int version)
{
    private enum Anchor { TopLeft, Centre, CentreLeft, TopRight, BottomCentre, TopCentre,
        Custom, CentreRight, BottomLeft, BottomRight }
    private enum Scope { None, Loop, Trigger, Invalid }

    private const int MaxCommands = 2_000_000, MaxSprites = 100_000, MaxImages = 4096;
    private readonly int offset = version < 5 ? 24 : 0;
    private readonly Dictionary<string, string> variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string, int), int[]> animations = [];
    private readonly List<StorySprite> sprites = [];
    private readonly List<StoryCommand> direct = [], nested = [];
    private readonly List<StoryLoop> loops = [];
    private readonly List<StoryTrigger> triggers = [];
    private int remaining = MaxCommands, expanded = 32 << 20, skipped, samples;
    private bool widescreen, useSkinSprites, once;
    private StoryVideo? video;
    private StoryLayer layer;
    private Vector2 origin, position;
    private int[]? frames;
    private double delay;
    private Scope scope;
    private StoryLoop loop;
    private StoryTrigger trigger;

    public static Storyboard? Read(ReadOnlySpan<char> text, ChartBody body, int version, string? background,
        bool widescreen, bool useSkinSprites, CancellationToken token)
    {
        var reader = new OsuStoryboard(body, version) { widescreen = widescreen, useSkinSprites = useSkinSprites };
        reader.Stream(text, false, token);
        if (!body.SharedStoryboard.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            reader.Stream(ChartReader.LegacyText(body.SharedStoryboard.Span), true, token);
        }
        if (reader.sprites.Count == 0 && reader.video == null) return null;
        int replacement = -1;
        if (!string.IsNullOrWhiteSpace(background) &&
            reader.images.TryGetValue(Normalize(background), out int image) &&
            reader.sprites.Any(s => s.Layer == StoryLayer.Background && s.Frames[0] == image))
            replacement = image;
        return new(reader.widescreen, reader.images.Keys.ToArray(), reader.sprites, replacement, reader.skipped)
        {
            UseSkinSprites = reader.useSkinSprites, Video = reader.video
        };
    }

    private void Stream(ReadOnlySpan<char> text, bool shared, CancellationToken token)
    {
        bool events = shared, definitions = false, general = false;
        foreach (var raw in text.EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = raw.TrimEnd();
            if (line.IsEmpty || line.TrimStart().StartsWith("//")) continue;
            if (line[0] == '[')
            {
                FinishSprite();
                events = line is "[Events]";
                definitions = line is "[Variables]";
                general = shared && line is "[General]";
                continue;
            }
            if (definitions)
            {
                line = line.TrimStart();
                int split = line.IndexOf('=');
                if (line[0] == '$' && split is > 1 and <= 128 && variables.Count < 1024 && line.Length <= 4096)
                    variables[line[..split].TrimEnd().ToString()] = line[(split + 1)..].TrimStart().ToString();
                continue;
            }
            if (general && line.StartsWith("WidescreenStoryboard:"))
                widescreen = line[(line.IndexOf(':') + 1)..].Trim() is "1";
            if (general && line.StartsWith("UseSkinSprites:"))
                useSkinSprites = line[(line.IndexOf(':') + 1)..].Trim() is "1";
            if (!events) continue;
            if (!body.ReadStoryboard && line[0] is not ('5' or 'S' or '$')) continue;
            if (line.Length > 65_536) { FinishSprite(); skipped++; continue; }
            if (line.Contains('$') && variables.Count > 0)
            {
                if (Expand(line) is not { } value) { FinishSprite(); skipped++; continue; }
                line = value;
            }
            int depth = 0;
            while (depth < line.Length && line[depth] is ' ' or '_' or '\t') depth++;
            line = line[depth..];
            if (line.IsEmpty || line.StartsWith("//")) continue;
            var type = Next(ref line);
            if (depth == 0)
            {
                FinishSprite();
                if (type is "5" or "Sample") Sample(line);
                else if (body.ReadStoryboard && type is "1" or "Video" && video == null &&
                         Number(Next(ref line), out double at))
                {
                    string path = Normalize(Filename(ref line));
                    if (path.Length is > 0 and <= 1024 &&
                        Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp"))
                        video = new(path, at + offset);
                }
                else if (body.ReadStoryboard && type is "4" or "Sprite" or "6" or "Animation")
                {
                    if (remaining <= 0 || sprites.Count >= MaxSprites || !Sprite(line, type is "6" or "Animation"))
                        skipped++;
                }
                continue;
            }
            if (frames == null || remaining <= 0) continue;
            if (depth == 1) FinishScope();
            if (type is "L" or "T")
            {
                FinishScope();
                scope = Scope.Invalid;
                if (type is "L" && Number(Next(ref line), out double start) &&
                    int.TryParse(Next(ref line), out int count) && count is >= 0 and <= 1_000_000)
                {
                    loop = new(start + offset, Math.Max(1, count), null!);
                    scope = Scope.Loop;
                }
                else if (type is "T" && Trigger(line, offset, out trigger)) scope = Scope.Trigger;
                else skipped++;
                continue;
            }
            if (scope == Scope.Invalid) continue;
            var list = scope == Scope.None ? direct : nested;
            int before = list.Count;
            if (!Parse(type, line, scope == Scope.None ? offset : 0, list, remaining))
            {
                list.RemoveRange(before, list.Count - before);
                skipped++;
            }
            remaining -= list.Count - before;
        }
        FinishSprite();
    }

    // Expand each reference once. Longest names take precedence and a value
    // containing its own name cannot recursively grow a line.
    private string? Expand(ReadOnlySpan<char> line)
    {
        if (expanded <= 0) return null;
        var result = new StringBuilder();
        int at;
        while ((at = line.IndexOf('$')) >= 0)
        {
            result.Append(line[..at]);
            line = line[at..];
            string? key = null;
            foreach (string name in variables.Keys)
                if ((key == null || name.Length > key.Length) && line.StartsWith(name, StringComparison.Ordinal)) key = name;
            result.Append(key == null ? "$" : variables[key]);
            line = line[(key?.Length ?? 1)..];
            if (result.Length > 65_536) return null;
        }
        result.Append(line);
        expanded -= result.Length;
        return expanded < 0 ? null : result.ToString();
    }

    private void Sample(ReadOnlySpan<char> line)
    {
        if (++samples > 100_000 || !Number(Next(ref line), out double time) || Math.Abs(time + offset) > 86_400_000 ||
            !Layer(Next(ref line), out var target)) { skipped++; return; }
        string path = Filename(ref line);
        if (path.Length > 1024) { skipped++; return; }
        int gain = Number(Next(ref line), out double volume) ? (int)volume : 100;
        body.Cue(time + offset, Normalize(path), gain, target);
    }

    private static bool Layer(ReadOnlySpan<char> value, out StoryLayer target) =>
        Enum.TryParse(value, true, out target) && target <= StoryLayer.Overlay;

    private bool Sprite(ReadOnlySpan<char> line, bool animation)
    {
        if (!Layer(Next(ref line), out layer)) return false;
        var anchor = Next(ref line);
        if (!Enum.TryParse<Anchor>(anchor, true, out var point))
            point = anchor is "Center" ? Anchor.Centre : Anchor.TopLeft;
        origin = point switch
        {
            Anchor.Centre => new(.5f, .5f), Anchor.CentreLeft => new(0, .5f),
            Anchor.TopRight => new(1, 0), Anchor.BottomCentre => new(.5f, 1),
            Anchor.TopCentre => new(.5f, 0), Anchor.CentreRight => new(1, .5f),
            Anchor.BottomLeft => new(0, 1), Anchor.BottomRight => new(1, 1), _ => default
        };
        string path = Normalize(Filename(ref line));
        if (path.Length is 0 or > 1024 || !Number(Next(ref line), out double x) ||
            !Number(Next(ref line), out double y)) return false;
        position = new((float)x, (float)y);
        int count = 0;
        delay = 0;
        once = false;
        if (animation)
        {
            if (!int.TryParse(Next(ref line), out count) || count is < 1 or > 2048 ||
                !Number(Next(ref line), out delay) || delay <= 0) return false;
            if (version < 6) delay = Math.Round(.015 * delay) * 1.186 * (1000 / 60f);
            delay = Math.Max(.01, delay);
            once = Next(ref line) is "LoopOnce" or "1";
        }
        var key = (path.ToLowerInvariant(), count);
        if (animations.TryGetValue(key, out frames)) return true;
        if (animations.Count >= MaxImages) return false;
        int[] ids = new int[Math.Max(count, 1)];
        int dot = path.LastIndexOf('.');
        if (dot <= path.LastIndexOf('/')) dot = path.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            string name = animation ? path.Insert(dot, i.ToString(System.Globalization.CultureInfo.InvariantCulture)) : path;
            if (!images.TryGetValue(name, out int id))
            {
                if (images.Count >= MaxImages) return false;
                images.Add(name, id = images.Count);
            }
            ids[i] = id;
        }
        animations.Add(key, frames = ids);
        return true;
    }

    private static string Normalize(string path)
    {
        path = path.Replace('\\', '/');
        while (path.StartsWith("./", StringComparison.Ordinal)) path = path[2..];
        return path;
    }

    private void FinishScope()
    {
        if (nested.Count != 0)
        {
            if (scope == Scope.Loop) loops.Add(loop with { Sequence = new(nested) });
            else if (scope == Scope.Trigger) triggers.Add(trigger with { Sequence = new(nested) });
            nested.Clear();
        }
        scope = Scope.None;
    }

    private void FinishSprite()
    {
        FinishScope();
        if (frames != null && (direct.Count > 0 || loops.Count > 0 || triggers.Count > 0))
            sprites.Add(new(layer, origin, position, frames, delay, once, direct.Count > 0 ? new(direct) : null,
                loops.ToArray(), triggers.ToArray()));
        direct.Clear();
        loops.Clear();
        triggers.Clear();
        frames = null;
    }
}
