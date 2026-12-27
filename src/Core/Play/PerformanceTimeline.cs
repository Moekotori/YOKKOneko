namespace YokkoNeko.Core.Play;

// Fixed-size history. Retain the lowest actual life reading and its exact
// timestamp in each interval, even if several hits recover it in one frame.
public sealed class PerformanceTimeline(int firstMs, int lastMs)
{
    private const int Bins = 240;
    private struct Segment
    {
        public bool Occupied;
        public double At, Last, Low, AccuracyAtLow, Life, Accuracy;
    }

    private readonly Segment[] bins = new Segment[Bins];
    private int length, worstBin = -1;
    private Sample worst = new(-1, 1, 1);
    private double previous = 1, damage;
    public int StartMs => firstMs;
    public int EndMs => lastMs;
    public int WorstMs => worst.At;
    public double WorstLoss { get; private set; }

    internal void Point(double at, double accuracy, double life)
    {
        int index = Math.Clamp((int)((at - firstMs) * Bins / Math.Max(1, lastMs - firstMs)), 0, Bins - 1);
        ref var bin = ref bins[index];
        if (!bin.Occupied || life < bin.Low)
        {
            bin.At = at;
            bin.Low = life;
            bin.AccuracyAtLow = accuracy;
        }
        bin.Occupied = true;
        bin.Last = at;
        bin.Life = life;
        bin.Accuracy = accuracy;
        length = Math.Max(length, index + 1);

        // Largest continuous loss, including equal readings between misses.
        damage = life > previous ? 0 : damage + previous - life;
        if (damage > WorstLoss + 1e-10)
        {
            WorstLoss = damage;
            worstBin = index;
            worst = new((int)Math.Round(at), life, accuracy);
        }
        previous = life;
    }

    public readonly record struct Sample(int At, double Life, double Accuracy);

    public Sample[] Samples() => Samples(out _);

    public Sample[] Samples(out int worstIndex)
    {
        worstIndex = -1;
        if (length == 0) return [];
        List<Sample> list = new(length * 2 + 2) { new(firstMs, 1, 1) };
        for (int i = 0; i < length; i++)
        {
            ref readonly var bin = ref bins[i];
            if (!bin.Occupied) continue;
            // Keep real hit times, including early heads and late deadlines
            // beyond the last note. The largest run of damage need not end at
            // the absolute minimum in this interval.
            var low = new Sample((int)Math.Round(bin.At), bin.Low, bin.AccuracyAtLow);
            var end = new Sample((int)Math.Round(bin.Last), bin.Life, bin.Accuracy);
            if (i == worstBin && worst.At < low.At)
            {
                worstIndex = list.Count;
                list.Add(worst);
            }
            list.Add(low);
            if (i == worstBin && worstIndex < 0)
            {
                if (low != worst) list.Add(worst);
                worstIndex = list.Count - 1;
            }
            if (list[^1] != end) list.Add(end);
        }
        if (list[1].At < firstMs) list[0] = new(list[1].At, 1, 1);
        return list.ToArray();
    }

    public double[] AccuracyCurve()
    {
        var result = new double[length];
        double value = 1;
        for (int i = 0; i < length; i++)
        {
            if (bins[i].Occupied) value = bins[i].Accuracy;
            result[i] = value;
        }
        return result;
    }
}
