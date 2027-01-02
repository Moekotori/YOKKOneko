namespace YokkoNeko.Core.Play;

// Successful physical inputs only. Welford's method keeps timing variance
// independent of how many frames the audio clock took to reach those inputs.
public sealed class TimingDistribution
{
    private double m2;
    public int Count { get; private set; }
    public int Early { get; private set; }
    public int Late { get; private set; }
    public double MeanMs { get; private set; }
    public double SpreadMs => Count == 0 ? 0 : Math.Sqrt(Math.Max(0, m2 / Count));
    public double UnstableRate => RateFromSpread(SpreadMs);
    internal static double RateFromSpread(double spreadMs) => 10 * spreadMs;

    internal void Clear()
    {
        Count = Early = Late = 0;
        MeanMs = m2 = 0;
    }

    internal void Sample(double error)
    {
        if (error < 0) Early++;
        if (error > 0) Late++;
        double delta = error - MeanMs;
        MeanMs += delta / ++Count;
        m2 += delta * (error - MeanMs);
    }
}

public sealed class LaneAnalysis
{
    public bool Scratch { get; internal init; }
    public TimingDistribution Timing { get; } = new();
    public int Judgements { get; private set; }
    public int Best { get; private set; }
    public int Mistakes { get; private set; }
    public double ErrorRate => (double)Mistakes / Math.Max(1, Judgements);
    public double BestRate => (double)Best / Math.Max(1, Judgements);

    internal void Record(Grade grade, bool mistake)
    {
        Judgements++;
        if (grade == Grade.Perfect) Best++;
        if (mistake) Mistakes++;
    }
}
