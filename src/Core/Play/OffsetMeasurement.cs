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
        double center = Median(values[..n]);
        for (int i = 0; i < n; i++) values[i] = Math.Abs(values[i] - center);
        // Median absolute deviation stays useful after a missed beat or stray key.
        double spread = Median(values[..n]);
        double limit = Math.Clamp(3 * spread, 20, 75);
        int kept = 0, accepted = 0;
        for (int i = 0; i < Beats; i++)
        {
            if ((Mask & (1 << i)) == 0 || Math.Abs(errors[i] - center) > limit) continue;
            values[kept++] = errors[i];
            accepted |= 1 << i;
        }
        double offset = kept > 0 ? Median(values[..kept]) : center;
        bool stable = kept >= MinimumHits && spread <= 25 && extras <= 3;
        return new((int)Math.Round(offset, MidpointRounding.AwayFromZero),
            (int)Math.Round(spread), kept, accepted, stable);
    }

    private static double Median(Span<double> values)
    {
        values.Sort();
        return (values[(values.Length - 1) / 2] + values[values.Length / 2]) * .5;
    }
}

public readonly record struct OffsetEstimate(int OffsetMs, int DeviationMs, int Kept, int Mask, bool Stable);
