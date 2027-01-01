using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal sealed record SimfileTiming(BeatTimeline Grid, double Offset, ScrollFactor[] Factors)
{
    public static bool HasLocal(Dictionary<string, string> fields) =>
        fields.Keys.Any(k => k is "BPMS" or "STOPS" or "FREEZES" or "DELAYS" or "WARPS" or "FAKES"
            or "OFFSET" or "SPEEDS" or "SCROLLS" or "TIMESIGNATURES");

    public static SimfileTiming Parse(Dictionary<string, string> song, Dictionary<string, string>? local,
        CancellationToken token, bool legacyWarps)
    {
        // A chart with its own BPM table has independent timing. Editors also write
        // partial overrides (e.g. only an offset) which still use the song's beats.
        string? Field(string key) => local?.GetValueOrDefault(key) ??
            (key == "OFFSET" || local?.ContainsKey("BPMS") != true ? song.GetValueOrDefault(key) : null);
        double offset = Field("OFFSET") is { Length: > 0 } raw ? -1000 * ChartReader.Number(raw) : 0;
        var changes = new BeatEvents();
        var tempo = new List<(double Beat, bool Bpm, double Value)>();
        foreach (var item in Entries(Field("BPMS"), token))
            if (item.Value != 0) tempo.Add((item.Beat, true, item.Value));
        foreach (var item in Entries(Field("STOPS") ?? Field("FREEZES"), token))
            tempo.Add((item.Beat, false, item.Value * 1000));
        AddTempo(changes, tempo, token);
        foreach (var item in Entries(Field("DELAYS"), token))
            changes.At(item.Beat).DelayMs += item.Value * 1000;
        // Before split timing, SSC could store the destination instead of
        // the length. Keep unversioned charts on the modern convention.
        foreach (var item in Entries(Field("WARPS"), token))
            changes.Warp(item.Beat, legacyWarps && item.Value > item.Beat ? item.Value - item.Beat : item.Value);
        foreach (var item in Entries(Field("FAKES"), token))
            changes.At(item.Beat).FakeEnd = Math.Round((item.Beat + item.Value) * 48) / 48;
        // GetDisplayedBeat extrapolates the earliest scroll segment backwards.
        double firstScrollBeat = double.PositiveInfinity, initialScroll = 1;
        foreach (var item in Entries(Field("SCROLLS"), token))
        {
            changes.At(item.Beat).Scroll = item.Value;
            if (item.Beat <= firstScrollBeat) (firstScrollBeat, initialScroll) = (item.Beat, item.Value);
        }
        foreach (var item in Entries(Field("TIMESIGNATURES"), token))
            changes.At(item.Beat).BarBeats = item.Value * 4 / (item.Extra ?? 4);

        var grid = changes.Build(token, initialScroll);
        // One SPEEDS entry per note row. Sort by beat before converting to
        // milliseconds, since a warp can project several rows to the same time.
        var speeds = new SortedDictionary<double, (double Scale, double Duration, bool Seconds)>();
        foreach (var item in Entries(Field("SPEEDS"), token))
            speeds[item.Beat] = (item.Value, item.Extra ?? 0, item.Seconds);
        var factors = new ScrollFactor[speeds.Count];
        double previous = 1;
        int index = 0;
        foreach (var (beat, speed) in speeds)
        {
            token.ThrowIfCancellationRequested();
            double at = grid.Arrival(beat);
            // Beat ramps finish on a note row. A decimal such as 0.667 must
            // resolve before the delay at 2/3, not a fraction of a row later.
            double ms = speed.Seconds ? speed.Duration * 1000 :
                grid.Arrival(Math.Round((beat + speed.Duration) * 48) / 48) - at;
            // StepMania uses the previous segment's target, even if a longer
            // ramp has not finished. A zero-length change takes effect at once.
            double from = index == 0 && speed.Duration <= 0 ? speed.Scale : previous;
            factors[index++] = new(at + offset, speed.Scale, Math.Max(0, ms)) { From = from };
            previous = speed.Scale;
        }
        return new(grid, offset, factors);
    }

    private static IEnumerable<(double Beat, double Value, double? Extra, bool Seconds)> Entries(
        string? text, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;
        int pos = 0, count = 0;
        while (pos < text.Length)
        {
            token.ThrowIfCancellationRequested();
            int comma = text.IndexOf(',', pos);
            if (comma < 0) comma = text.Length;
            var entry = text[pos..comma].Trim();
            pos = comma + 1;
            if (entry.Length == 0) continue;
            var fields = entry.Split('=', 4, StringSplitOptions.TrimEntries);
            if (fields.Length < 2 || ++count > 250_000) throw new InvalidDataException("issue.sim.timing");
            string position = fields[0];
            bool rows = position.EndsWith('r') || position.EndsWith('R');
            double beat = ChartReader.Number(rows ? position[..^1] : position);
            // Both StepMania and Etterna use 48 note rows per quarter note.
            beat = Math.Round(beat * (rows ? 1 : 48)) / 48;
            yield return (beat, ChartReader.Number(fields[1]),
                fields.Length > 2 ? ChartReader.Number(fields[2]) : null, fields.Length > 3 && fields[3] == "1");
        }
    }

    // Old .sm files encode warps as negative stops, negative BPM or a very fast
    // section. Time resumes once positive tempo has paid back the skipped duration.
    private static void AddTempo(BeatEvents changes, List<(double Beat, bool Bpm, double Value)> events,
        CancellationToken token)
    {
        double bpm = 120, previous = 0, debt = 0;
        double? warp = null;
        foreach (var (beat, isBpm, value) in events.OrderBy(x => x.Beat).ThenByDescending(x => x.Bpm))
        {
            token.ThrowIfCancellationRequested();
            if (warp != null && bpm <= 1_000_000)
            {
                debt -= (beat - previous) * 60_000 / bpm;
                if (bpm > 0 && debt <= 0)
                {
                    changes.Warp(warp.Value, beat + debt * bpm / 60_000 - warp.Value);
                    warp = null;
                    debt = 0;
                }
            }
            previous = beat;
            if (isBpm)
            {
                bpm = value;
                if (bpm is < 0 or > 1_000_000) warp ??= beat;
                else changes.At(beat).Bpm = bpm;
            }
            else if (value < 0 || warp != null)
            {
                warp ??= beat;
                debt -= value;
                if (debt < 0)
                {
                    changes.Warp(warp.Value, beat - warp.Value);
                    changes.At(beat).StopMs += -debt;
                    warp = bpm is < 0 or > 1_000_000 ? beat : null;
                    debt = 0;
                }
            }
            else changes.At(beat).StopMs += value;
        }
        if (warp != null)
        {
            if (bpm is < 0 or > 1_000_000) throw new InvalidDataException("issue.sim.scroll");
            changes.Warp(warp.Value, previous + debt * bpm / 60_000 - warp.Value);
        }
    }
}
