namespace YokkoNeko.Runtime.Play;

public readonly record struct LaneInput(long Timestamp, int Lane, bool Down);

public interface IRoundKeyboard : IDisposable
{
    string Status { get; }
    int Begin(int[] physicalKeys, LaneInputQueue destination, AlternateKey alternate = default);
    void End();
    bool Connected { get; }
}

// Exactly one platform writer and one gameplay reader per round.
// A lost up edge invalidates the whole capture. The owner pauses and asks for a re-grip.
public sealed class LaneInputQueue(Action? wake = null)
{
    private const int Mask = 511;
    private readonly LaneInput[] edges = new LaneInput[Mask + 1];
    private int read, write, pressed, lost;
    internal bool Pending => read != Volatile.Read(ref write);
    public bool HasPressedKeys => Volatile.Read(ref pressed) != 0;
    public bool Overflowed => Volatile.Read(ref lost) != 0;
    // Only the reader may reset a queue, after the platform writer has stopped.
    internal void ResetAfterCapture()
    {
        read = Volatile.Read(ref write);
        pressed = 0;
    }

    public void Invalidate()
    {
        if (Interlocked.Exchange(ref lost, 1) == 0) wake?.Invoke();
    }

    public void Capture(long timestamp, int lane, bool down)
    {
        if ((uint)lane >= Core.Play.PlayChart.MaxLanes || Overflowed || ((pressed & (1 << lane)) != 0) == down) return;
        int next = (write + 1) & Mask;
        if (next == Volatile.Read(ref read)) { Invalidate(); return; }
        pressed ^= 1 << lane;
        edges[write] = new(timestamp, lane, down);
        Volatile.Write(ref write, next);
        wake?.Invoke();
    }

    public bool TryRead(long through, out LaneInput edge)
    {
        edge = default;
        if (read == Volatile.Read(ref write) || edges[read].Timestamp > through) return false;
        edge = edges[read];
        Volatile.Write(ref read, (read + 1) & Mask);
        return true;
    }
}
