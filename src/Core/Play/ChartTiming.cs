namespace YokkoNeko.Core.Play;

// Positive periods start a beat section. Negative periods change scroll velocity only.
public readonly record struct TimingChange(double At, double Period)
{
    public int Meter { get; init; } = 4;
    public bool OmitFirstBar { get; init; }
    public byte SampleSet { get; init; }
    public byte Volume { get; init; } = 100;
}

public sealed class ChartTiming
{
    public static ChartTiming Default { get; } = new([]);
    private readonly record struct Segment(double At, double BeatOrigin, double Period, double Position, double Speed);
    private readonly Segment[] segments;
    private readonly TimingChange[] measures;
    private readonly double[] firstBars;
    private readonly TimingChange[] points;

    public ChartTiming(IEnumerable<TimingChange> changes)
    {
        points = changes.OrderBy(p => p.At).ToArray();
        measures = points.Where(p => p.Period > 0).ToArray();
        firstBars = new double[measures.Length + 1];
        firstBars[^1] = double.PositiveInfinity;
        for (int i = measures.Length - 1; i >= 0; i--)
        {
            var measure = measures[i];
            double candidate = measure.At + (measure.OmitFirstBar ? BarLength(measure) : 0);
            firstBars[i] = i + 1 < measures.Length && candidate >= measures[i + 1].At - .00001
                ? firstBars[i + 1] : candidate;
        }
        var first = points.FirstOrDefault(p => p.Period > 0);
        double initial = first.Period > 0 ? Math.Clamp(first.Period, 1, 60000) : 500;
        segments = new Segment[points.Length + 1];
        var last = segments[0] = new(0, first.At, initial, 0, 1);
        for (int i = 0; i < points.Length; i++)
        {
            var (at, value) = points[i];
            double position = last.Position + (at - last.At) * last.Speed;
            double period = value > 0 ? Math.Clamp(value, 1, 60000) : last.Period;
            double velocity = value < 0 ? Math.Clamp(-100 / value, .1, 10) : 1;
            last = segments[i + 1] = new(at, value > 0 ? at : last.BeatOrigin, period,
                position, Math.Clamp(initial / period * velocity, .01, 100));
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
        int next = UpperBound(measures, after);
        if (next > 0)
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

    public double LastBeat(double ms)
    {
        var s = At(ms);
        return s.BeatOrigin + Math.Floor((ms - s.BeatOrigin) / s.Period) * s.Period;
    }

    public double ScrollPosition(double ms)
    {
        var s = At(ms);
        return s.Position + (ms - s.At) * s.Speed;
    }
}
