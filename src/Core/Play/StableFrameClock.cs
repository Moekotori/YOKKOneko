namespace YokkoNeko.Core.Play;

// Stable records updates even if the key mask did not change. Keep just the
// sample times. An empty clock denotes ordinary continuous local input.
public readonly struct StableFrameClock
{
    private readonly int[]? times;
    private readonly double offset;

    internal StableFrameClock(ReadOnlySpan<int> samples)
    {
        for (int i = 0; i < samples.Length; i++)
            if (samples[i] is < -60000 or > 86460000 || i > 0 && samples[i] <= samples[i - 1])
                throw new InvalidDataException("issue.replay.time");
        times = samples.IsEmpty ? null : samples.ToArray();
    }

    private StableFrameClock(int[] times, double offset) => (this.times, this.offset) = (times, offset);
    internal StableFrameClock Shift(double ms) => times == null ? default : new(times, ms);

    // Compare in chart time so an exclusive release boundary stays exclusive
    // even after applying the v4 beatmap offset or a study adjustment.
    private int LowerBound(double time)
    {
        int lo = 0, hi = times!.Length;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (times[mid] + offset < time) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    internal bool Sampled => times != null;
    internal ReadOnlySpan<int> Times => times;

    internal double AtOrAfter(double time)
    {
        if (times == null) return time;
        int index = LowerBound(time);
        return index == times.Length ? double.PositiveInfinity : times[index] + offset;
    }
}
