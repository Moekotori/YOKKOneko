namespace YokkoNeko.Core.Play;

// One sample per successful physical head (including lifts). Miss deadlines, roll pulses,
// held tails and coincident stacked heads must not skew a calibration suggestion.
public sealed class RoundAnalysis(int firstMs, int lastMs)
{
    private readonly int[] offsets = new int[1001];
    private readonly double[] accuracy = new double[96];
    private readonly bool[] occupied = new bool[96];
    private double sum, squares;
    public int Hits { get; private set; }
    public int Early { get; private set; }
    public int Late { get; private set; }
    public double MeanMs => sum / Math.Max(1, Hits);
    public double SpreadMs => Math.Sqrt(Math.Max(0, squares / Math.Max(1, Hits) - MeanMs * MeanMs));

    internal void Head(double error)
    {
        int ms = Math.Clamp((int)Math.Round(error), -500, 500);
        offsets[500 + ms]++;
        Hits++;
        if (ms < 0) Early++;
        if (ms > 0) Late++;
        sum += error;
        squares += error * error;
    }

    internal void Point(double at, double value)
    {
        int frame = Math.Clamp((int)((at - firstMs) * accuracy.Length / Math.Max(1, lastMs - firstMs)), 0, accuracy.Length - 1);
        occupied[frame] = true;
        accuracy[frame] = value;
    }

    public int MedianMs
    {
        get
        {
            if (Hits == 0) return 0;
            int count = 0, left = -1;
            for (int i = 0; i < offsets.Length; i++)
            {
                count += offsets[i];
                if (left < 0 && count > (Hits - 1) / 2) left = i;
                if (count > Hits / 2) return (int)Math.Round((left + i) / 2d - 500);
            }
            return 0;
        }
    }

    public int[] Histogram()
    {
        var bins = new int[41];
        for (int i = 0; i < offsets.Length; i++)
            bins[Math.Clamp((int)Math.Round((i - 500) / 5d) + 20, 0, 40)] += offsets[i];
        return bins;
    }

    public double[] Curve()
    {
        int length = Array.LastIndexOf(occupied, true) + 1;
        double[] result = new double[length];
        double value = 1;
        for (int i = 0; i < length; i++)
        {
            if (occupied[i]) value = accuracy[i];
            result[i] = value;
        }
        return result;
    }
}
