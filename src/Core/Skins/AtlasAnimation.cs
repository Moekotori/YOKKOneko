namespace YokkoNeko.Core.Skins;

// Frame times are absolute ends in seconds, precomputed on import.
public sealed record AtlasAnimation(int[] Cells, double[] Ends, bool Loop = true)
{
    public int Cell(double seconds, bool loop)
    {
        if (Cells.Length == 0 || Cells.Length != Ends.Length || !(Ends[^1] > 0)) return 0;
        double t = Math.Max(0, seconds);
        if (Loop && loop) t %= Ends[^1];
        int low = 0, high = Ends.Length - 1;
        while (low < high)
        {
            int mid = (low + high) >> 1;
            if (t < Ends[mid]) high = mid;
            else low = mid + 1;
        }
        return Cells[low];
    }
}
