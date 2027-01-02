using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class OsuReader
{
    public static ChartMetadata? Read(ReadOnlySpan<char> text, CancellationToken token, ChartBody? body,
        bool legacyTiming = false)
    {
        var objects = body?.Notes;
        List<float>? positions = objects == null ? null : new(objects.Capacity);
        Dictionary<string, int>? customLayers = null;
        var timing = new OsuTiming(body != null || legacyTiming);
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        string? background = null;
        bool objectsSection = false;
        Span<Range> ranges = stackalloc Range[5];
        int version = 0, notes = 0, holds = 0;
        double end = double.MinValue, start = double.MaxValue;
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

                case "[Events]" when background == null || body != null:
                    var kind = Next(ref line);
                    if (body != null && (kind.SequenceEqual("2") || kind.Equals("Break", StringComparison.OrdinalIgnoreCase))
                        && int.TryParse(Next(ref line), out int from) && int.TryParse(Next(ref line), out int to)
                        && from >= 0 && to > from && to <= 86_400_000 && (body.Breaks?.Count ?? 0) < 4096)
                    {
                        int shift = version < 5 ? 24 : 0;
                        (body.Breaks ??= []).Add(new(from + shift, to + shift));
                    }
                    else if (background == null && (kind.SequenceEqual("0") || kind.Equals("Background", StringComparison.OrdinalIgnoreCase)))
                    {
                        Next(ref line);
                        string image = Filename(ref line);
                        if (!BgaMedia.IsVideo(image)) background = image;
                    }
                    else if (background == null && (kind.SequenceEqual("1") || kind.Equals("Video", StringComparison.OrdinalIgnoreCase)))
                    {
                        Next(ref line);
                        string image = Filename(ref line);
                        if (Path.GetExtension(image).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
                            background = image;
                    }
                    break;

                case "[TimingPoints]":
                    timing.Add(line, version < 5 ? 24 : 0);
                    break;

                case "[HitObjects]":
                    var x = Next(ref line);
                    Next(ref line);
                    double time = ChartReader.Number(Next(ref line));
                    double head = time;
                    start = Math.Min(start, time);
                    if (!int.TryParse(Next(ref line), out int type) || (type & (1 | 2 | 8 | 128)) == 0)
                        throw new InvalidDataException("issue.osu.hit_object");
                    var sound = Next(ref line);
                    var sample = line;
                    bool spinner = (type & 8) != 0;
                    if ((type & 128) != 0)
                    {
                        var tail = sample;
                        // Some converted mania maps put the sample in a separate CSV field.
                        int split = tail.IndexOfAny(':', ',');
                        sample = split >= 0 ? tail[(split + 1)..] : default;
                        // Legacy mania animation maps can give a hold a zero or
                        // negative duration. Lazer keeps its head at the original time.
                        var valueText = split < 0 ? tail : tail[..split];
                        double release = valueText.IsEmpty ? head : ChartReader.Number(valueText);
                        time = Math.Max(time, release);
                        if (time > head) holds++;
                    }
                    else if (spinner)
                    {
                        double until = ChartReader.Number(Next(ref sample));
                        if (fields.GetValueOrDefault("Mode") != "3") time = Math.Max(time, until);
                        else if (until - time >= 100) { time = until; holds++; }
                    }
                    else if ((type & 2) != 0 && fields.GetValueOrDefault("Mode") == "3")
                    {
                        // Old mania-specific maps can encode a hold as a slider. Only these
                        // scans need a timing table. Keep the normal summary path lightweight.
                        if (body == null && !legacyTiming) return Read(text, token, null, legacyTiming: true);
                        Next(ref sample); // path
                        if (!int.TryParse(Next(ref sample), out int spans) || spans is < 1 or > 9000)
                            throw new InvalidDataException("issue.osu.slider_repeats");
                        var length = Next(ref sample);
                        double pixels = length.IsEmpty ? 0 : ChartReader.Number(length);
                        double ms = head + (version < 5 ? 24 : 0);
                        double multiplier = Math.Clamp(Number("SliderMultiplier", 1.4), .4, 3.6);
                        double duration = pixels * spans * timing.SliderPeriod(ms) / (100 * multiplier);
                        if (duration is < 0 or > 86_400_000) throw new InvalidDataException("issue.osu.slider_duration");
                        time += Math.Truncate(duration);
                        if (time > head) holds++;
                        Next(ref sample); // edge sounds
                        Next(ref sample); // edge banks
                    }
                    end = Math.Max(end, time);
                    notes++;
                    if (objects != null)
                    {
                        if (objects.Count >= 250_000 || head < -1000 || time > PlayChart.MaxNoteTimeMs - (version < 5 ? 24 : 0))
                            throw new InvalidDataException("issue.osu.note");
                        // Preserve fractional x coordinates until the key count is known.
                        positions!.Add(spinner ? -1 : (float)Math.Clamp(ChartReader.Number(x), 0, 512));
                        if (body!.AnalysisOnly)
                        {
                            objects.Add(new(0, (int)head, (int)time));
                            break;
                        }
                        byte.TryParse(sound, out byte flags);
                        int count = sample.Split(ranges, ':');
                        byte normal = 0, addition = 0, gain = 0;
                        int index = 0;
                        if (count > 0) byte.TryParse(sample[ranges[0]], out normal);
                        if (count > 1) byte.TryParse(sample[ranges[1]], out addition);
                        if (count > 2) int.TryParse(sample[ranges[2]], out index);
                        if (count > 3) byte.TryParse(sample[ranges[3]], out gain);
                        int custom = 0;
                        if (count > 4 && !sample[ranges[4]].IsEmpty)
                        {
                            // Gain belongs to the hit. Reuse the layer so simultaneous
                            // identical references can share one prepared voice.
                            string file = sample[ranges[4]].Trim().ToString();
                            customLayers ??= new(StringComparer.OrdinalIgnoreCase);
                            if (!customLayers.TryGetValue(file, out custom))
                            {
                                custom = body!.Layer(file, 0);
                                if (custom != 0) customLayers.Add(file, custom);
                            }
                        }
                        objects.Add(new(0, (int)head, (int)time)
                            { Sample = new(flags, normal, addition, gain) { Layer = custom, SampleIndex = index } });
                    }
                    break;
            }
        }

        if (!objectsSection || version <= 0 ||
            (notes == 0 && !fields.ContainsKey("Title") && !fields.ContainsKey("TitleUnicode")))
            throw new InvalidDataException("issue.osu.sections");
        ChartFormat format = fields.GetValueOrDefault("Mode", "0") switch
        {
            "3" => ChartFormat.OsuMania,
            "0" => ChartFormat.OsuStandard,
            "1" => ChartFormat.OsuTaiko,
            "2" => ChartFormat.OsuCatch,
            _ => throw new InvalidDataException("issue.osu.mode")
        };
        bool mania = format == ChartFormat.OsuMania;
        double Number(string name, double fallback) =>
            fields.TryGetValue(name, out string? value) ? ChartReader.Number(value) : fallback;
        double cs = Number("CircleSize", mania ? 4 : 5);
        double od = Number("OverallDifficulty", 5);
        int? keys = mania ? (int)Math.Round(cs) : null;
        if (keys is < 1 or > ChartMetadata.MaxManiaKeys)
            throw new InvalidDataException("issue.osu.key_count");
        int offset = version < 5 ? 24 : 0;
        timing.Prepare();
        double common = mania ? timing.CommonPeriod(end + offset) : 0;
        string? audio = fields.GetValueOrDefault("AudioFilename")?.Trim('"');
        if (objects != null)
        {
            if (keys == null || !ChartMetadata.PlayableManiaKeys(keys.Value)) throw new InvalidDataException("issue.osu.keys");
            byte defaultSet = fields.GetValueOrDefault("SampleSet", "Normal").ToLowerInvariant() switch
                { "soft" => 2, "drum" => 3, _ => 1 };
            body!.ReplayOffsetMs = offset;
            body.Timing = timing.Build(start + offset, end + offset, common, defaultSet,
                Math.Clamp(Number("SliderMultiplier", 1.4), .4, 3.6), token);
            var samples = body.AnalysisOnly ? null : new OsuSamples(body, defaultSet);
            var spinners = new OsuSpinnerLanes(Number("HPDrainRate", 5), cs, od, Number("ApproachRate", od));
            for (int i = 0; i < objects.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var n = objects[i];
                int lane = positions![i] < 0 ? spinners.Next(keys.Value) :
                    Math.Min(keys.Value - 1, (int)(positions[i] / (512f / keys.Value)));
                n = n with { Lane = lane, StartMs = n.StartMs + offset, EndMs = n.EndMs + offset };
                if (samples != null)
                    n = n with { BeatColor = timing.Color(n.StartMs),
                        Sample = samples.Bind(n.Sample, body.Timing.SamplePointAt(n.StartMs)) };
                objects[i] = n;
            }
            if (int.TryParse(fields.GetValueOrDefault("AudioLeadIn"), out int lead))
                body.AudioLeadInMs = Math.Clamp(lead, 0, 30_000);
            if (!body.AnalysisOnly)
                body.Storyboard = OsuStoryboard.Read(text, body, version, background, audio,
                    fields.GetValueOrDefault("WidescreenStoryboard") == "1", fields.GetValueOrDefault("UseSkinSprites") == "1", token);
        }

        int? Id(string name, int minimum = 1) =>
            int.TryParse(fields.GetValueOrDefault(name), out var id) && id >= minimum ? id : null;

        return new ChartMetadata(
            format,
            fields.GetValueOrDefault("Title") ?? fields.GetValueOrDefault("TitleUnicode") ?? "Untitled",
            fields.GetValueOrDefault("Artist") ?? fields.GetValueOrDefault("ArtistUnicode") ?? "Unknown",
            fields.GetValueOrDefault("Creator", "Unknown"), fields.GetValueOrDefault("Version", ""),
            keys, notes, holds, timing.InitialBpm, notes == 0 ? null : end + offset,
            audio, background, Id("PreviewTime", 0),
            TitleUnicode: fields.GetValueOrDefault("TitleUnicode"), ArtistUnicode: fields.GetValueOrDefault("ArtistUnicode"),
            BeatmapId: Id("BeatmapID"), BeatmapSetId: Id("BeatmapSetID"),
            CommonBpm: mania && timing.InitialBpm.HasValue ? 60000 / common : null,
            PlayableLengthMs: mania && notes > 0 ? end - start : null,
            Osu: new(fields.GetValueOrDefault("Source", ""), fields.GetValueOrDefault("Tags", ""),
                cs, od, Number("ApproachRate", od), Number("HPDrainRate", 5)));
    }

    internal static string Filename(ref ReadOnlySpan<char> line)
    {
        if (!line.StartsWith("\"") || line[1..].IndexOf('"') is not (>= 0 and var close)) return Next(ref line).ToString();
        string name = line.Slice(1, close).ToString();
        line = line[(close + 2)..].TrimStart();
        if (line.StartsWith(",")) line = line[1..];
        return name;
    }

    internal static ReadOnlySpan<char> Next(ref ReadOnlySpan<char> line)
    {
        int comma = line.IndexOf(',');
        var field = comma < 0 ? line : line[..comma];
        line = comma < 0 ? default : line[(comma + 1)..].TrimStart();
        return field.Trim();
    }
}
