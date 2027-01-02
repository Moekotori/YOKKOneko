namespace YokkoNeko.Core.Play;

// Tap times are on the calibration track itself. The saved global, chart and
// display offsets never enter the estimate, even on a second measurement.
public sealed class OffsetMeasurement
{
    public const int IntervalMs = 500;
    public const int CountIn = 4;
    public const int Beats = 12;
    public const int FirstClickMs = 500;
    public const int FirstTapMs = FirstClickMs + CountIn * IntervalMs;
    public const int WindowMs = 210;
    public const int EndMs = FirstTapMs + (Beats - 1) * IntervalMs + WindowMs + 90;
    public const int MinimumHits = 8;
    private const int MaxDriftMs = 40;
    private readonly double[] errors = new double[Beats];
    private double lastTap = double.NegativeInfinity;
    private int extras;
    public int Mask { get; private set; }
    public int Hits { get; private set; }
    public double ErrorAt(int index) => errors[index];

    public bool Tap(double trackMs)
    {
        if (!double.IsFinite(trackMs) || trackMs < FirstTapMs - WindowMs || trackMs >= EndMs ||
            trackMs - lastTap < 75) return false;
        lastTap = trackMs;
        int beat = (int)Math.Round((trackMs - FirstTapMs) / IntervalMs);
        double error = trackMs - (FirstTapMs + beat * IntervalMs);
        if ((uint)beat >= Beats || Math.Abs(error) > WindowMs || (Mask & (1 << beat)) != 0)
        {
            extras++;
            return false;
        }
        Mask |= 1 << beat;
        errors[beat] = error;
        Hits++;
        return true;
    }

    public OffsetEstimate Estimate()
    {
        if (Hits == 0) return default;
        Span<double> values = stackalloc double[Beats];
        int n = 0;
        for (int i = 0; i < Beats; i++)
            if ((Mask & (1 << i)) != 0) values[n++] = errors[i];
        var (center, spread) = Summarize(values[..n]);
        double limit = Math.Clamp(3 * spread, 20, 75);
        int kept = 0, accepted = 0;
        for (int i = 0; i < Beats; i++)
        {
            if ((Mask & (1 << i)) == 0 || Math.Abs(errors[i] - center) > limit) continue;
            values[kept++] = errors[i];
            accepted |= 1 << i;
        }
        // The displayed deviation describes the same taps as the proposed offset.
        // Still check the original spread so trimming cannot rescue an erratic run.
        var (offset, deviation) = kept > 0 ? Summarize(values[..kept]) : (center, spread);
        var issue = extras > 3 ? TapIssue.Repeated
            : Hits < MinimumHits ? TapIssue.TooFew
            : kept < MinimumHits || spread > 25 || deviation > 25 ? TapIssue.Scattered
            : Math.Abs(Drift(accepted)) > MaxDriftMs ? TapIssue.Drift
            : TapIssue.None;
        return new((int)Math.Round(offset, MidpointRounding.AwayFromZero),
            (int)Math.Round(deviation, MidpointRounding.AwayFromZero), kept, accepted, issue);
    }

    // Theil–Sen slope over actual beat indices, including gaps. A steady rush
    // or slowdown can have a small MAD but no single useful fixed offset.
    private double Drift(int accepted)
    {
        Span<double> slopes = stackalloc double[Beats * (Beats - 1) / 2];
        int n = 0, first = Beats, last = 0;
        for (int i = 0; i < Beats; i++)
        {
            if ((accepted & (1 << i)) == 0) continue;
            first = Math.Min(first, i);
            last = i;
            for (int j = first; j < i; j++)
                if ((accepted & (1 << j)) != 0)
                    slopes[n++] = (errors[i] - errors[j]) / (i - j);
        }
        return Median(slopes[..n]) * (last - first);
    }

    private static (double Median, double Deviation) Summarize(Span<double> values)
    {
        double center = Median(values);
        for (int i = 0; i < values.Length; i++) values[i] = Math.Abs(values[i] - center);
        return (center, Median(values));
    }

    private static double Median(Span<double> values)
    {
        values.Sort();
        return (values[(values.Length - 1) / 2] + values[values.Length / 2]) * .5;
    }
}

public enum TapIssue { TooFew, Repeated, Scattered, Drift, None }

public readonly record struct OffsetEstimate(int OffsetMs, int DeviationMs, int Kept, int Mask, TapIssue Issue)
{
    public bool Stable => Issue == TapIssue.None;
}
