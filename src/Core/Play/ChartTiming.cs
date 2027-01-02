namespace YokkoNeko.Core.Play;

// Positive periods start a beat section. Negative periods change scroll velocity only.
public readonly record struct TimingChange(double At, double Period)
{
    public int Meter { get; init; } = 4;
    public bool OmitFirstBar { get; init; }
    public bool Hidden { get; init; }
    public byte SampleSet { get; init; }
    public int SampleIndex { get; init; }
    public byte Volume { get; init; } = 100;
    public double? BeatOrigin { get; init; }
    public double? BeatAtChange { get; init; }
    public bool Paused { get; init; }
}

public sealed class ChartTiming
{
    public static ChartTiming Default { get; } = new([]);
    private readonly record struct Segment(double At, double BeatOrigin, double Period, double Position, double Speed,
        double EffectBeat);
    private readonly Segment[] segments;
    private readonly TimingChange[] measures;
    private readonly double[] firstBars;
    private readonly TimingChange[] points;
    private readonly ScrollTrack[] tracks;
    private readonly double[]? bars;
    public bool LegacyLongNotes { get; init; }
    public bool HasExplicitBars => bars is { Length: > 0 };
    public int ScrollGroupCount => Math.Max(1, tracks.Length);
    public bool NeedsVisibilityIndex => tracks.Length > 1 || tracks.Length == 1 && tracks[0].NeedsIndex;
    internal ReadOnlySpan<double> BarTimes => bars;
    internal ReadOnlySpan<TimingChange> TempoChanges => measures;

    public ChartTiming(IEnumerable<TimingChange> changes, ScrollTrack[]? scrollTracks = null, double[]? barTimes = null,
        double? referencePeriod = null)
    {
        tracks = scrollTracks ?? [];
        bars = barTimes;
        points = changes.OrderBy(p => p.At).ThenBy(p => p.Period < 0).ToArray();
        measures = points.Where(p => p.Period > 0).ToArray();
        firstBars = new double[measures.Length + 1];
        firstBars[^1] = double.PositiveInfinity;
        for (int i = measures.Length - 1; i >= 0; i--)
        {
            var measure = measures[i];
            double candidate = measure.At + (measure.OmitFirstBar ? BarLength(measure) : 0);
            firstBars[i] = measure.Hidden || i + 1 < measures.Length && candidate >= measures[i + 1].At - .00001
                ? firstBars[i + 1] : candidate;
        }
        var first = points.FirstOrDefault(p => p.Period > 0);
        double initial = first.Period > 0 ? Math.Clamp(first.Period, 1, 60000) : 500;
        segments = new Segment[points.Length + 1];
        double baseline = referencePeriod.HasValue ? Math.Clamp(referencePeriod.Value, 1, 60000) : initial;
        var last = segments[0] = new(0, first.At, initial, 0, baseline / initial,
            (first.BeatAtChange ?? 0) - first.At / initial);
        for (int i = 0; i < points.Length; i++)
        {
            var (at, value) = points[i];
            double position = last.Position + (at - last.At) * last.Speed;
            double period = value > 0 ? Math.Clamp(value, 1, 60000) : last.Period;
            double velocity = value < 0 ? Math.Clamp(-100 / value, .01, 10) : 1;
            double elapsed = i > 0 && points[i - 1].Paused ? 0 : (at - last.At) / last.Period;
            last = segments[i + 1] = new(at, points[i].BeatOrigin ?? (value > 0 ? at : last.BeatOrigin), period,
                position, Math.Clamp(baseline / period * velocity, .00001, 100),
                points[i].BeatAtChange ?? last.EffectBeat + elapsed);
        }
    }

    private static int UpperBound(TimingChange[] values, double ms)
    {
        int lo = 0, hi = values.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (values[mid].At <= ms) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    private Segment At(double ms) => segments[UpperBound(points, ms)];

    public TimingChange SamplePointAt(double ms)
    {
        int index = UpperBound(points, ms);
        return index == 0 ? new TimingChange(0, 500) : points[index - 1];
    }

    private static double BarLength(TimingChange p) => Math.Clamp(p.Period, 1, 60000) * Math.Clamp(p.Meter, 1, 64);

    // The next red timing point starts its own measure. Inherited SV points do not reset the meter.
    public double NextBar(double after)
    {
        if (bars != null)
        {
            int index = Array.BinarySearch(bars, after);
            index = index < 0 ? ~index : index + 1;
            return index < bars.Length ? bars[index] : double.PositiveInfinity;
        }
        int next = UpperBound(measures, after);
        if (next > 0 && !measures[next - 1].Hidden)
        {
            var current = measures[next - 1];
            double step = BarLength(current);
            double bar = current.At + (Math.Floor((after - current.At) / step) + 1) * step;
            if (bar <= after + .00001) bar += step;
            if (next == measures.Length || bar < measures[next].At - .00001) return bar;
        }
        return firstBars[next];
    }

    public double PeriodAt(double ms) => At(ms).Period;
    internal double NextPeriodChange(double ms)
    {
        int index = UpperBound(measures, ms);
        return index < measures.Length ? measures[index].At : double.PositiveInfinity;
    }

    // Keep song beats continuous over BPM and scroll changes. Beat-based charts
    // supply exact anchors where a warp skips beats without advancing the audio.
    public double EffectBeat(double ms)
    {
        int index = UpperBound(points, ms);
        var s = segments[index];
        if (index > 0 && points[index - 1].Paused) ms = s.At;
        return s.EffectBeat + (ms - s.At) / s.Period;
    }

    public double LastBeat(double ms)
    {
        int index = UpperBound(points, ms);
        var s = segments[index];
        if (index > 0 && points[index - 1].Paused) ms = s.At;
        return s.BeatOrigin + Math.Floor((ms - s.BeatOrigin) / s.Period) * s.Period;
    }

    internal IEnumerable<ScrollSection> Sections(int group, double start, double end)
    {
        if (tracks.Length > 0) return tracks[group].Sections(start, end);
        return TimingSections(start, end);
    }

    private IEnumerable<ScrollSection> TimingSections(double start, double end)
    {
        int i = UpperBound(points, start);
        while (start < end)
        {
            double next = i < points.Length ? Math.Min(end, points[i].At) : end;
            if (next > start) yield return new(start, next, segments[i].Speed, 1, 1);
            start = next;
            i++;
        }
    }

    public double ScrollScale(double ms, int group = 0) => tracks.Length == 0 ? 1 : tracks[group].Scale(ms);

    public bool ScrollReversed(double ms, int group = 0) =>
        tracks.Length > 0 && tracks[group].IsReversed(ms);

    public ScrollBounds ScrollRange(double start, double end, int group = 0) => Extent(start, end, group).Bounds;

    internal ScrollExtent Extent(double start, double end, int group) =>
        tracks.Length > 0 ? tracks[group].Extent(start, end, LegacyLongNotes)
            : ScrollExtent.Between(Point(start, 0), Point(end, 0));

    public double ScrollPosition(double ms, int group = 0) => Point(ms, group).Value;

    internal ScrollPoint Point(double ms, int group)
    {
        if (tracks.Length > 0) return tracks[group].Point(ms);
        var s = At(ms);
        return new(s.Position + (ms - s.At) * s.Speed);
    }
}
