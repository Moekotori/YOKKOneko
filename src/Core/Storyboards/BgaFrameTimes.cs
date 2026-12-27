namespace YokkoNeko.Core.Storyboards;

// The same image may be active on several planes, each with its own start time.
public sealed class BgaFrameTimes(int[] endsMs, int plays)
{
    public int FrameAt(double elapsed)
    {
        if (elapsed <= 0 || endsMs.Length < 2) return 0;
        int duration = endsMs[^1];
        if (plays > 0 && elapsed >= (double)duration * plays) return endsMs.Length - 1;
        double phase = elapsed % duration;
        int low = 0, high = endsMs.Length - 1;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (phase < endsMs[mid]) high = mid;
            else low = mid + 1;
        }
        return low;
    }
}
