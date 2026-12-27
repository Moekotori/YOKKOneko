using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class DjmaxReader
{
    public static ChartMetadata Read(ReadOnlySpan<byte> bytes, bool respect, string? fileName,
        ChartBody? body, CancellationToken token)
    {
        var pattern = new DjmaxBinary(bytes, respect, token);
        var (title, difficulty, buttons) = Describe(fileName, respect, pattern.Active);
        var tracks = Tracks(respect, buttons, pattern.Active);
        int keys = !respect && buttons == 5 ? 5 : tracks.Length;
        var notes = new NoteSummary(body, tracks.Length);
        var clock = pattern.Tempos.Build(token);
        double lastBeat = 0;
        string? backing = null, sample = null;
        foreach (var sound in pattern.Sounds)
        {
            token.ThrowIfCancellationRequested();
            double beat = pattern.Beat(sound.Tick);
            double at = clock.Time(beat);
            int lane = Array.IndexOf(tracks, sound.Track);
            string? path = sound.Volume > 0 ? pattern.Files.GetValueOrDefault(sound.Id) : null;
            if (lane < 0)
            {
                backing ??= path;
                body?.Cue(at, path, sound.Volume);
                continue;
            }
            sample ??= path;
            double end = sound.Duration > 6 ? pattern.Beat((long)sound.Tick + sound.Duration) : beat;
            lastBeat = Math.Max(lastBeat, end);
            notes.Add(lane, at, clock.Time(end), NoteSummary.Color(beat),
                new HitSample { Layer = body?.Layer(path, sound.Volume) ?? 0 });
        }
        if (notes.Count == 0) throw new InvalidDataException("issue.chart.djmax");
        if (body != null) body.Timing = clock.Timing(0, lastBeat);
        return new(ChartFormat.Djmax, title, "Unknown", respect ? "RESPECT" : "Online", difficulty, keys, notes.Count,
            notes.Holds, clock.InitialBpm, notes.End, backing ?? sample, null, PlayableLengthMs: notes.Length);
    }

    // PT Online adds two outer keys to its five central tracks. In RESPECT the
    // two analog tracks sit outside the regular keys and the 8B FX pair.
    private static int[] Tracks(bool respect, int buttons, int active)
    {
        if (!respect) return buttons == 7 ? [10, 3, 4, 5, 6, 7, 11] : [-1, 3, 4, 5, 6, 7, -1];
        bool sides = (active & ((1 << 2) | (1 << 9))) != 0;
        return buttons switch
        {
            4 => sides ? [2, 3, 4, 5, 6, 9] : [3, 4, 5, 6],
            5 => [2, 3, 4, 5, 6, 7, 9],
            6 => sides ? [2, 3, 4, 5, 6, 7, 8, 9] : [3, 4, 5, 6, 7, 8],
            _ => sides ? [2, 10, 3, 4, 5, 6, 7, 8, 11, 9] : [10, 3, 4, 5, 6, 7, 8, 11]
        };
    }

    private static (string Title, string Difficulty, int Buttons) Describe(string? fileName, bool respect, int active)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName) ?? "";
        string[] parts = stem.Split('_');
        int buttons = 0, split = parts.Length;
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            string part = parts[i].ToUpperInvariant();
            if (part.Length < 2) continue;
            if (respect ? part.Length == 2 && part[1] == 'B' && part[0] is '4' or '5' or '6' or '8'
                        : part[1] == 'K' && part[0] is '5' or '7')
            {
                buttons = part[0] - '0';
                split = i;
                if (i > 0 && parts[i - 1].ToUpperInvariant() is "EZ" or "NM" or "HD" or "MX" or "SC") split--;
                if (split > 0 && parts[split - 1].Equals("ORG", StringComparison.OrdinalIgnoreCase)) split--;
                break;
            }
        }
        if (buttons == 0) buttons = InferButtons(respect, active);
        string title = string.Join('_', parts, 0, split);
        string difficulty = split == parts.Length ? $"{buttons}{(respect ? "B" : "K")}" :
            string.Join(' ', parts, split, parts.Length - split);
        return (string.IsNullOrWhiteSpace(title) ? "DJMAX" : title, difficulty, buttons);
    }

    private static int InferButtons(bool respect, int active)
    {
        bool outer = (active & ((1 << 10) | (1 << 11))) != 0;
        if (!respect) return outer ? 7 : 5;
        if (outer) return 8;
        if ((active & (1 << 8)) != 0) return 6;
        return (active & (1 << 7)) != 0 ? 5 : 4;
    }
}
