namespace YokkoNeko.Core.Play;

// Keep ranked, *finished* 400 ms peaks with their weighted prefix sums.
// Inserting the changing peak is then a binary search and one suffix rescale.
// At rank 320 the remaining weights are below 2e-15 each.
internal sealed class TimedManiaStars(double[] output)
{
    internal const double Scale = .018, Weight = .9;
    private const int Limit = 320;
    private readonly double[] heights = new double[Limit];
    private readonly double[] sums = new double[Limit + 1];
    private readonly double[] weights = new double[Limit + 1];
    private int count;
    public double Last => output[^1];

    private int Rank(double peak)
    {
        int start = 0, end = count;
        while (start < end)
        {
            int mid = (start + end) / 2;
            if (heights[mid] >= peak) start = mid + 1;
            else end = mid;
        }
        return start;
    }

    public void CompleteSection(double peak)
    {
        int rank = Rank(peak);
        if (rank == Limit) return;
        count = Math.Min(Limit, count + 1);
        Array.Copy(heights, rank, heights, rank + 1, count - rank - 1);
        heights[rank] = peak;
        weights[0] = 1;
        for (int i = rank; i < count; i++)
        {
            sums[i + 1] = sums[i] + weights[i] * heights[i];
            weights[i + 1] = weights[i] * Weight;
        }
    }

    public void Record(int index, double peak)
    {
        int rank = Rank(peak);
        double weight = rank == 0 ? 1 : weights[rank];
        output[index] = Scale * (sums[rank] + weight * peak + Weight * (sums[count] - sums[rank]));
    }
}
