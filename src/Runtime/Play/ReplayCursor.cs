using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// The same ordered cursor feeds normal playback, large frame jumps and silent rebuilds.
// Convert each event once on consumption, leaving the original recording untouched.
internal sealed class ReplayCursor
{
    public ReplayTimeline Timeline { get; }
    public ReadOnlyMemory<byte> Density { get; }
    private int next;

    public ReplayCursor(ReplayTimeline timeline, int endMs)
    {
        Timeline = timeline;
        if (endMs > 0) Density = Presses(timeline.Inputs, endMs);
    }

    private byte[] Presses(ReadOnlySpan<PlayInput> inputs, int end)
    {
        Span<int> counts = stackalloc int[120];
        counts.Clear();
        int peak = 1;
        foreach (var input in inputs)
        {
            if (!input.Down) continue;
            double at = input.TimeMs + Timeline.OffsetMs;
            int slot = (int)Math.Clamp(at * counts.Length / end, 0, counts.Length - 1);
            peak = Math.Max(peak, ++counts[slot]);
        }
        var density = new byte[counts.Length];
        for (int i = 0; i < counts.Length; i++) density[i] = (byte)Math.Round(counts[i] * 255d / peak);
        return density;
    }

    public void Reset() => next = 0;

    public bool TryRead(double through, out PlayInput input)
    {
        var events = Timeline.Inputs;
        double offset = Timeline.OffsetMs;
        if (next >= events.Length || events[next].TimeMs + offset > through)
        {
            input = default;
            return false;
        }
        var item = events[next++];
        input = item with { TimeMs = item.TimeMs + offset };
        return true;
    }
}
