using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class OsuReader
{
    public static ChartMetadata? Read(ReadOnlySpan<char> text, CancellationToken token, List<Note>? objects = null, List<TimingChange>? timing = null)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        string? background = null;
        bool objectsSection = false;
        Span<Range> ranges = stackalloc Range[5];
        List<(double Start, double Period)>? beats = objects == null ? null : [];
        int version = 0, notes = 0, holds = 0;
        double bpm = 0, end = double.MinValue, start = double.MaxValue;
        foreach (var raw in text.EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = raw.Trim();
            if (line.IsEmpty || line.StartsWith("//")) continue;
            if (line.StartsWith("osu file format v"))
            {
                int.TryParse(line["osu file format v".Length..], out version);
                continue;
            }
            if (line[0] == '[')
            {
                section = line.ToString();
                objectsSection |= section == "[HitObjects]";
                continue;
            }

            switch (section)
            {
                case "[General]" or "[Metadata]" or "[Difficulty]":
                    int colon = line.IndexOf(':');
                    if (colon <= 0) break;
                    string key = line[..colon].Trim().ToString();
                    string value = line[(colon + 1)..].Trim().ToString();
                    if (value.Length > 0) fields[key] = value;
                    break;

                case "[Events]" when background == null:
                    var kind = Next(ref line);
                    if (kind.SequenceEqual("0") || kind.Equals("Background", StringComparison.OrdinalIgnoreCase))
                    {
                        Next(ref line);
                        int close = line.StartsWith("\"") ? line[1..].IndexOf('"') : -1;
                        background = close >= 0
                            ? line.Slice(1, close).ToString()
                            : Next(ref line).ToString();
                    }
                    break;

                case "[TimingPoints]" when bpm == 0 || beats != null:
                    var at = Next(ref line);
                    double beatLength = ChartReader.Number(Next(ref line));
                    if (timing != null && beatLength != 0)
                    {
                        double startTime = ChartReader.Number(at) + (version < 5 ? 24 : 0);
                        if (Math.Abs(startTime) > 100_000_000 || timing.Count >= 250_000)
                            throw new InvalidDataException("谱面时间点超出支持范围");
                        int.TryParse(Next(ref line), out int meter);
                        byte.TryParse(Next(ref line), out byte bank);
                        Next(ref line);
                        byte.TryParse(Next(ref line), out byte volume);
                        Next(ref line);
                        int.TryParse(Next(ref line), out int effects);
                        timing.Add(new(startTime, beatLength)
                        {
                            Meter = meter > 0 ? meter : 4, OmitFirstBar = (effects & 8) != 0, SampleSet = bank,
                            Volume = volume is > 0 and <= 100 ? volume : (byte)100
                        });
                    }
                    if (beatLength > 0)
                    {
                        if (bpm == 0) bpm = 60000 / beatLength;
                        beats?.Add((ChartReader.Number(at), beatLength));
                    }
                    break;

                case "[HitObjects]":
                    var x = Next(ref line);
                    Next(ref line);
                    double time = ChartReader.Number(Next(ref line));
                    double head = time;
                    start = Math.Min(start, time);
                    if (!int.TryParse(Next(ref line), out int type) || (type & (1 | 2 | 8 | 128)) == 0)
                        throw new InvalidDataException("Invalid osu! hit object.");
                    var sound = Next(ref line);
                    var sample = line;
                    if ((type & (128 | 8)) != 0)
                    {
                        var tail = sample;
                        int split = tail.IndexOf(':');
                        sample = split >= 0 ? tail[(split + 1)..] : default;
                        double release = ChartReader.Number(split < 0 ? tail : tail[..split]);
                        time = Math.Max(time, release);
                        if ((type & 128) != 0) holds++;
                    }
                    if (objects != null)
                    {
                        if (objects.Count >= 250_000 || (type & (1 | 128)) == 0 ||
                            !int.TryParse(x, out int position) || position is < 0 or > 512 ||
                            head < -1000 || time > 86_400_000 || ((type & 128) != 0 && time <= head))
                            throw new InvalidDataException("不支持的 osu!mania 音符");
                        // Keep the raw x until CircleSize and file version are known.
                        byte.TryParse(sound, out byte flags);
                        int count = sample.Split(ranges, ':');
                        byte normal = 0, addition = 0, gain = 0;
                        if (count > 0) byte.TryParse(sample[ranges[0]], out normal);
                        if (count > 1) byte.TryParse(sample[ranges[1]], out addition);
                        if (count > 3) byte.TryParse(sample[ranges[3]], out gain);
                        objects.Add(new(position, (int)head, (int)time)
                            { Sample = new(flags, normal, addition, gain) });
                    }
                    end = Math.Max(end, time);
                    notes++;
                    break;
            }
        }

        if (!objectsSection || version <= 0 || !double.IsFinite(bpm) ||
            (notes == 0 && !fields.ContainsKey("Title") && !fields.ContainsKey("TitleUnicode")))
            throw new InvalidDataException("Missing osu! header, hit objects section or invalid timing.");
        ChartFormat format = fields.GetValueOrDefault("Mode", "0") switch
        {
            "3" => ChartFormat.OsuMania,
            "0" => ChartFormat.OsuStandard,
            "1" => ChartFormat.OsuTaiko,
            "2" => ChartFormat.OsuCatch,
            _ => throw new InvalidDataException("Invalid osu! mode.")
        };
        bool mania = format == ChartFormat.OsuMania;
        double Number(string name, double fallback) =>
            fields.TryGetValue(name, out string? value) ? ChartReader.Number(value) : fallback;
        double cs = Number("CircleSize", mania ? 4 : 5);
        double od = Number("OverallDifficulty", 5);
        int? keys = mania ? (int)Math.Round(cs) : null;
        if (keys is < 1 or > 20)
            throw new InvalidDataException("Invalid osu!mania key count.");
        if (objects != null)
        {
            if (keys is not (4 or 7)) throw new InvalidDataException("请选择 4K 或 7K 的 osu!mania 谱面");
            int offset = version < 5 ? 24 : 0;
            byte defaultSet = fields.GetValueOrDefault("SampleSet", "Normal").ToLowerInvariant() switch
                { "soft" => 2, "drum" => 3, _ => 1 };
            if (timing != null)
                for (int i = 0; i < timing.Count; i++)
                    if (timing[i].SampleSet is < 1 or > 3)
                        timing[i] = timing[i] with { SampleSet = defaultSet };
            beats!.Sort((a, b) => a.Start.CompareTo(b.Start));
            for (int i = 0; i < objects.Count; i++)
            {
                var n = objects[i];
                int lane = Math.Min(keys.Value - 1, n.Lane * keys.Value / 512);
                objects[i] = n with { Lane = lane, StartMs = n.StartMs + offset, EndMs = n.EndMs + offset,
                    BeatColor = BeatColor(beats, n.StartMs), Sample = timing?.Count == 0 && n.Sample.Normal == 0
                        ? n.Sample with { Normal = defaultSet } : n.Sample };
            }
        }

        int? Id(string name, int minimum = 1) =>
            int.TryParse(fields.GetValueOrDefault(name), out var id) && id >= minimum ? id : null;

        return new ChartMetadata(
            format,
            fields.GetValueOrDefault("Title") ?? fields.GetValueOrDefault("TitleUnicode") ?? "Untitled",
            fields.GetValueOrDefault("Artist") ?? fields.GetValueOrDefault("ArtistUnicode") ?? "Unknown",
            fields.GetValueOrDefault("Creator", "Unknown"), fields.GetValueOrDefault("Version", ""),
            keys, notes, holds, bpm > 0 ? bpm : null, notes == 0 ? null : end + (version < 5 ? 24 : 0),
            fields.GetValueOrDefault("AudioFilename")?.Trim('"'), background, Id("PreviewTime", 0),
            TitleUnicode: fields.GetValueOrDefault("TitleUnicode"), ArtistUnicode: fields.GetValueOrDefault("ArtistUnicode"),
            BeatmapId: Id("BeatmapID"), BeatmapSetId: Id("BeatmapSetID"),
            PlayableLengthMs: mania && notes > 0 ? end - start : null,
            Osu: new(fields.GetValueOrDefault("Source", ""), fields.GetValueOrDefault("Tags", ""),
                cs, od, Number("ApproachRate", od), Number("HPDrainRate", 5)));
    }

    // Etterna's note-colour order: quarters, eighths, triplets, sixteenths, etc.
    private static byte BeatColor(List<(double Start, double Period)> beats, int ms)
    {
        if (beats.Count == 0) return 0;
        int lo = 0, hi = beats.Count;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (beats[mid].Start <= ms) lo = mid;
            else hi = mid;
        }
        var point = beats[lo];
        int row = (int)Math.Round((ms - point.Start) / point.Period * 48);
        ReadOnlySpan<int> steps = [48, 24, 16, 12, 8, 6, 4];
        for (byte i = 0; i < steps.Length; i++)
            if (row % steps[i] == 0) return i;
        return 7;
    }

    private static ReadOnlySpan<char> Next(ref ReadOnlySpan<char> line)
    {
        int comma = line.IndexOf(',');
        var field = comma < 0 ? line : line[..comma];
        line = comma < 0 ? default : line[(comma + 1)..].TrimStart();
        return field.Trim();
    }
}
