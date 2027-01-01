using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Malody and simfiles place events on beats. Resolve them once in double precision,
// then round only the final note endpoints to the game's millisecond clock.
internal sealed class BeatEvents
{
    internal sealed class Change
    {
        public double? Bpm, Scroll, BarBeats;
        public double StopMs, DelayMs, Jump;
        public double WarpEnd = double.NegativeInfinity, FakeEnd = double.NegativeInfinity;
    }

    private readonly SortedDictionary<double, Change> events = new() { [0] = new() };

    public Change At(double beat)
    {
        if (!double.IsFinite(beat) || Math.Abs(beat) > 10_000_000)
            throw new InvalidDataException("issue.chart.beat");
        if (events.TryGetValue(beat, out var entry)) return entry;
        if (events.Count >= 250_000) throw new InvalidDataException("issue.chart.timing_count");
        return events[beat] = new();
    }

    public void Warp(double beat, double length)
    {
        if (length <= 0) return;
        // Simfiles write row boundaries as rounded decimal beats (e.g. 0.667).
        // Snap the end too, or the first note after a warp can be swallowed.
        double end = Math.Round((beat + length) * 48) / 48;
        if (end <= beat) return;
        At(end);
        var point = At(beat);
        point.WarpEnd = Math.Max(end, point.WarpEnd);
    }

    public BeatTimeline Build(CancellationToken token, double initialScroll = 1)
    {
        double bpm = events.Values.FirstOrDefault(e => e.Bpm.HasValue)?.Bpm ?? 120;
        double after = 0, previous = 0, period = 0, scroll = initialScroll, bar = 4;
        double warpEnd = double.NegativeInfinity, fakeEnd = double.NegativeInfinity;
        var entries = new BeatTimeline.Part[events.Count];
        int i = 0;
        double origin = 0;
        foreach (var (beat, point) in events)
        {
            token.ThrowIfCancellationRequested();
            double before = after + Math.Max(0, beat - Math.Max(previous, warpEnd)) * period;
            if (beat == 0) origin = before;
            bpm = point.Bpm ?? bpm;
            if (!double.IsFinite(bpm) || bpm is <= 0 or > 10_000_000 || point.StopMs < 0 || point.DelayMs < 0)
                throw new InvalidDataException("issue.chart.tempo");
            period = 60_000 / bpm;
            warpEnd = Math.Max(warpEnd, point.WarpEnd);
            fakeEnd = Math.Max(fakeEnd, point.FakeEnd);
            scroll = point.Scroll ?? scroll;
            bar = point.BarBeats ?? bar;
            if (!double.IsFinite(bar) || bar is < (1d / 48) or > 1024)
                throw new InvalidDataException("issue.chart.measure");
            double row = before + point.DelayMs;
            after = row + point.StopMs;
            if (!double.IsFinite(after)) throw new InvalidDataException("issue.chart.time");
            entries[i++] = new(beat, before, row, after, period, scroll, bar, warpEnd > beat, fakeEnd, point.Jump);
            previous = beat;
        }
        return new(entries, origin);
    }
}

internal sealed class BeatTimeline(BeatTimeline.Part[] parts, double origin)
{
    internal readonly record struct Part(double Beat, double Before, double Row, double After,
        double Period, double Scroll, double BarBeats, bool Warped, double FakeEnd, double Jump);

    public double InitialBpm => 60_000 / parts[0].Period;
    public double BpmAt(double beat) => 60_000 / At(beat).Period;

    private Part At(double beat)
    {
        int lo = 0, hi = parts.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (parts[mid].Beat <= beat) lo = mid;
            else hi = mid;
        }
        return parts[lo];
    }

    public double Time(double beat)
    {
        var p = At(beat);
        if (beat == p.Beat) return p.Row - origin;
        if (beat < p.Beat) return p.Before + (beat - p.Beat) * p.Period - origin;
        return p.After + (p.Warped ? 0 : (beat - p.Beat) * p.Period) - origin;
    }

    // SPEEDS ramps use the instant the row is reached, before a same-row DELAY.
    public double Arrival(double beat)
    {
        var p = At(beat);
        return beat == p.Beat ? p.Before - origin : Time(beat);
    }

    public bool Judged(double beat)
    {
        var p = At(beat);
        return beat >= p.FakeEnd && (!p.Warped || beat == p.Beat && p.Before < p.After);
    }

    public ChartTiming Timing(double offset, double lastBeat, IEnumerable<ScrollFactor>? factors = null,
        double[]? explicitBars = null, double? referenceBpm = null)
    {
        var points = new List<TimingChange>();
        var bars = new List<double>();
        int barCount = 0;
        double bar = 0, barBeats = 4;
        foreach (var p in parts)
        {
            while (explicitBars == null && bar < p.Beat - .000001 && bar <= lastBeat)
            {
                AddBar(bar);
                bar += barBeats;
            }
            if (p.BarBeats != barBeats) (bar, barBeats) = (Math.Max(0, p.Beat), p.BarBeats);
            double phase = (p.Beat - Math.Floor(p.Beat)) * p.Period;
            if (p.Before < p.After)
            {
                double before = p.Before - origin + offset;
                points.Add(new(before, p.Period)
                    { BeatOrigin = before - phase, BeatAtChange = p.Beat, Paused = true });
            }
            double after = p.After - origin + offset;
            points.Add(new(after, p.Period) { BeatOrigin = after - phase, BeatAtChange = p.Beat });
        }
        while (explicitBars == null && bar <= lastBeat)
        {
            AddBar(bar);
            bar += barBeats;
        }
        return new(points, [BeatScroll.Build(parts, origin, offset, factors, referenceBpm)], explicitBars ?? bars.ToArray());

        void AddBar(double beat)
        {
            // A warp can collapse millions of bars to the same timestamp.
            if (++barCount > 250_000) throw new InvalidDataException("issue.chart.barlines");
            double at = Time(beat) + offset;
            if (bars.Count == 0 || at > bars[^1] + .00001) bars.Add(at);
        }
    }
}
