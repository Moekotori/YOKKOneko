using System.Numerics;
using System.Text;
using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.OsuReader;
using static YokkoNeko.Import.OsuStoryCommands;

namespace YokkoNeko.Import;

// A decoder is scoped to one selected difficulty. No sprite, variable or
// command data is retained by the library index or the song preview.
internal sealed class OsuStoryboard(ChartBody body, int version, bool inspecting = false)
{
    private enum Anchor { TopLeft, Centre, CentreLeft, TopRight, BottomCentre, TopCentre,
        Custom, CentreRight, BottomLeft, BottomRight }
    private const int MaxSprites = 100_000, MaxImages = 4096;
    private readonly int offset = version < 5 ? 24 : 0;
    private readonly Dictionary<string, string> variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string, int), int[]> animations = [];
    private readonly List<StorySprite> sprites = [];
    private readonly OsuStoryGroups groups = new(version < 5 ? 24 : 0);
    private int expanded = 32 << 20, skipped, samples;
    private bool widescreen, useSkinSprites, once;
    private readonly SortedDictionary<double, StoryVideo> videos = [];
    private StoryVideo? video, backgroundMovie;
    private Vector2? backgroundOffset;
    private StoryLayer layer;
    private Vector2 origin, position;
    private int[]? frames;
    private double delay;

    public static Storyboard? Read(ReadOnlySpan<char> text, ChartBody body, int version, string? background, string? audio,
        bool widescreen, bool useSkinSprites, CancellationToken token)
    {
        var reader = new OsuStoryboard(body, version) { widescreen = widescreen, useSkinSprites = useSkinSprites };
        reader.ReadEvents(text, audio, token);
        var shift = reader.backgroundOffset ?? default;
        if (reader.sprites.Count == 0 && reader.videos.Count == 0 && shift == default) return null;
        var clips = reader.videos.Values.ToArray();
        for (int i = 1; i < clips.Length; i++)
            clips[i - 1] = clips[i - 1] with { EndMs = clips[i].StartMs };
        int replacement = -1;
        if (!string.IsNullOrWhiteSpace(background) &&
            reader.images.TryGetValue(Normalize(background), out int image) &&
            reader.sprites.Any(s => s.Layer == StoryLayer.Background && s.Frames[0] == image))
            replacement = image;
        return new(reader.widescreen, reader.images.Keys.ToArray(), reader.sprites, replacement, reader.skipped, clips)
        {
            UseSkinSprites = reader.useSkinSprites, BackgroundOffset = shift
        };
    }

    // Reuse event names, variables and numeric syntax without compiling a full board for search.
    public static (bool Storyboard, bool Video) Inspect(ReadOnlySpan<char> text, ReadOnlyMemory<byte> shared,
        string? audio, Func<string, bool> hasVideo, CancellationToken token)
    {
        var reader = new OsuStoryboard(new() { ReadStoryboard = true, ReadVideo = true, SharedStoryboard = shared },
            14, inspecting: true);
        reader.ReadEvents(text, audio, token);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var clip in reader.videos.Values)
        {
            token.ThrowIfCancellationRequested();
            if (paths.Add(clip.Path) && hasVideo(clip.Path)) return (reader.sprites.Count != 0, true);
            if (paths.Count == BgaMedia.MaxVideoPaths) break;
        }
        return (reader.sprites.Count != 0, false);
    }

    private void ReadEvents(ReadOnlySpan<char> text, string? audio, CancellationToken token)
    {
        Stream(text, false, token);
        if (!body.SharedStoryboard.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            Stream(ChartReader.LegacyText(body.SharedStoryboard.Span), true, token);
        }
        if (!body.ReadVideo || videos.Count > 0) return;
        // Some maps use the same MP4 for the music and picture, with no Video event.
        if (backgroundMovie == null && audio?.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) == true)
            backgroundMovie = new(Normalize(audio), 0);
        if (backgroundMovie is { } movie) videos.Add(movie.StartMs, movie);
    }

    private void Stream(ReadOnlySpan<char> text, bool shared, CancellationToken token)
    {
        bool events = shared, definitions = false, general = false;
        foreach (var raw in text.EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = raw.TrimEnd();
            if (line.IsEmpty || line.TrimStart().StartsWith("//")) continue;
            if (line.TrimStart()[0] == '[')
            {
                FinishElement();
                line = line.TrimStart();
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
            if (general && line.IndexOf(':') is > 0 and var colon)
            {
                var name = line[..colon].Trim();
                if (name is "WidescreenStoryboard") widescreen = line[(colon + 1)..].Trim() is "1";
                if (name is "UseSkinSprites") useSkinSprites = line[(colon + 1)..].Trim() is "1";
            }
            if (!events) continue;
            if (!body.ReadStoryboard && !body.ReadVideo && line[0] is not ('5' or 'S' or '$')) continue;
            if (frames == null && (inspecting || video == null) && line[0] is ' ' or '_' or '\t') continue;
            if (line.Length > 65_536) { FinishElement(); skipped++; continue; }
            if (line.Contains('$') && variables.Count > 0)
            {
                if (Expand(line) is not { } value) { FinishElement(); skipped++; continue; }
                line = value;
            }
            int depth = 0;
            while (depth < line.Length && line[depth] is ' ' or '_' or '\t') depth++;
            line = line[depth..];
            if (line.IsEmpty || line.StartsWith("//")) continue;
            var type = Next(ref line);
            if (depth == 0)
            {
                FinishElement();
                if (!inspecting && type is "5" or "Sample") Sample(line);
                else if (type is "0" || type.Equals("Background", StringComparison.OrdinalIgnoreCase))
                {
                    var time = Next(ref line);
                    string path = Filename(ref line);
                    if (BgaMedia.IsVideo(path))
                    {
                        if (body.ReadVideo && path.Length <= 1024 && Number(time, out double start))
                            backgroundMovie ??= new(Normalize(path), start + offset) { Offset = ReadOffset(line) };
                    }
                    else if (body.ReadStoryboard) backgroundOffset ??= ReadOffset(line);
                }
                else if (body.ReadVideo && (type is "1" || type.Equals("Video", StringComparison.OrdinalIgnoreCase)) && videos.Count < 32768 &&
                         Number(Next(ref line), out double at))
                {
                    string path = Normalize(Filename(ref line));
                    if (path.Length is > 0 and <= 1024 &&
                        Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp"))
                    {
                        if (!videos.ContainsKey(at + offset))
                            video = new StoryVideo(path, at + offset) { Offset = ReadOffset(line) };
                    }
                }
                else if (body.ReadStoryboard && (!inspecting || sprites.Count == 0) && type is "4" or "Sprite" or "6" or "Animation")
                {
                    if (groups.Full || sprites.Count >= MaxSprites || !Sprite(line, type is "6" or "Animation"))
                        skipped++;
                }
                continue;
            }
            if ((frames != null || video != null) && !groups.Read(depth, type, line)) skipped++;
        }
        FinishElement();
    }

    private static Vector2 ReadOffset(ReadOnlySpan<char> line) =>
        new(Number(Next(ref line), out double x) ? (float)x : 0,
            Number(Next(ref line), out double y) ? (float)y : 0);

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
        Enum.TryParse(value, true, out target) && target <= StoryLayer.Video;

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

    private void FinishElement()
    {
        if (video == null && frames == null) return;
        var (commands, triggers) = groups.Finish();
        if (video is { } clip)
            videos.Add(clip.StartMs, clip with { Commands = commands, Triggers = triggers });
        else if (frames != null && (commands != null || triggers.Length > 0))
            sprites.Add(new(layer, origin, position, frames, delay, once, commands, triggers));
        video = null;
        frames = null;
    }
}
