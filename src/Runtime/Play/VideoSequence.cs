using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// Two bounded queues per active BGA plane. While one presents, the other
// prepares the next cut. Neither opening a file nor joining a worker runs in Present.
public sealed class VideoSequence : IDisposable
{
    private readonly StoryVideo[] clips;
    private readonly VideoFrames[] slots;
    private int previous = -1;
    // Valid after Present returns true, including frames that reuse the texture.
    public ref readonly StoryVideo Current => ref clips[previous];

    public VideoSequence(StoryVideo[] clips, Func<string, IVideoDecoder> open)
    {
        this.clips = clips;
        IVideoDecoder Load(int index) => open(clips[index].Path);
        slots = new VideoFrames[Math.Min(2, clips.Length)];
        for (int i = 0; i < slots.Length; i++) slots[i] = new VideoFrames(Load, i);
    }

    public bool Present(double ms, out VideoFrame? update)
    {
        update = null;
        int lo = 0, hi = clips.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (clips[mid].StartMs <= ms) lo = mid + 1;
            else hi = mid;
        }
        int index = lo - 1;
        if (index != previous)
        {
            if (index >= 0) slots[index & 1].Select(index);
            if (lo < clips.Length) slots[lo & 1].Select(lo);
            previous = index;
        }
        if (index < 0 || ms >= clips[index].EndMs) return false;
        return slots[index & 1].Present(ms - clips[index].StartMs, out update);
    }

    public void Dispose()
    {
        foreach (var slot in slots) slot.Dispose();
    }
}
