namespace YokkoNeko.Runtime.Play;

public readonly record struct LaneInput(long Timestamp, int Lane, bool Down);

public interface IRoundKeyboard : IDisposable
{
    string Status { get; }
    int Begin(int[] physicalKeys);
    void End();
    bool Overflowed { get; }
    bool TryRead(long through, out LaneInput input);
}

// Exactly one platform writer and one gameplay reader per round.
// A lost up edge invalidates the whole capture. The owner pauses and asks for a re-grip.
public sealed class LaneInputQueue
{
    private const int Mask = 511;
    private readonly LaneInput[] edges = new LaneInput[Mask + 1];
    private int read, write, pressed, lost;
    public bool Overflowed => Volatile.Read(ref lost) != 0;
    public void Invalidate() => Volatile.Write(ref lost, 1);

    public void Capture(long timestamp, int lane, bool down)
    {
        if ((uint)lane >= 7 || Overflowed || ((pressed & (1 << lane)) != 0) == down) return;
        int next = (write + 1) & Mask;
        if (next == Volatile.Read(ref read)) { Invalidate(); return; }
        pressed ^= 1 << lane;
        edges[write] = new(timestamp, lane, down);
        Volatile.Write(ref write, next);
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
