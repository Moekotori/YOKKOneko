using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// Two bounded queues per active BGA plane. While one presents, the other
// prepares the next cut. Neither opening a file nor joining a worker runs in Present.
public sealed class VideoSequence : IDisposable
{
    private readonly StoryVideo[] clips;
    private readonly VideoFrames[] slots;
    private int previous = -1;
    private double? lastTrigger;
    // Valid after Present returns true, including frames that reuse the texture.
    public ref readonly StoryVideo Current => ref clips[previous];

    public VideoSequence(StoryVideo[] clips, Func<string, IVideoDecoder> open)
    {
        this.clips = clips;
        IVideoDecoder Load(int index) => open(clips[index].Path);
        slots = new VideoFrames[Math.Min(2, clips.Length)];
        for (int i = 0; i < slots.Length; i++) slots[i] = new VideoFrames(Load, i);
    }

    // A miss selects the POOR assignment on the chart but starts the media at
    // local time zero. Regular planes always run on chart time.
    public bool Present(double ms, out VideoFrame? update, double? triggeredAt = null)
    {
        update = null;
        double at = triggeredAt ?? ms;
        int lo = 0, hi = clips.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (clips[mid].StartMs <= at) lo = mid + 1;
            else hi = mid;
        }
        int index = lo - 1;
        if (index != previous || triggeredAt != lastTrigger)
        {
            if (index >= 0) slots[index & 1].Select(index);
            if (lo < clips.Length) slots[lo & 1].Select(lo);
            previous = index;
            lastTrigger = triggeredAt;
        }
        if (index < 0 || at >= clips[index].EndMs) return false;
        return slots[index & 1].Present(ms - (triggeredAt ?? clips[index].StartMs), out update,
            loop: clips[index].Plane == BgaPlane.Underlay, playback: clips[index].Playback);
    }

    public void Dispose()
    {
        foreach (var slot in slots) slot.Dispose();
    }
}
