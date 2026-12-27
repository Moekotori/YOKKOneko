namespace YokkoNeko.Runtime.Play;

// A diagnostic session owns its own capture, never the current round or its recording.
public sealed class KeyProbe : IDisposable
{
    private readonly IRoundKeyboard? keyboard;
    private readonly LaneInputQueue raw = new();
    private readonly KeyHistory[] lanes;
    private int dirty;
    public int RawMask { get; }
    public int Held { get; private set; }
    public int Peak { get; private set; }
    public int Presses { get; private set; }
    public long LastEdge { get; private set; }
    public KeyHistory Lane(int index) => lanes[index];
    public KeyExercises Exercises { get; }
    public KeyProgress Progress(int index, long now) => Exercises.Progress(index, lanes[index], now);

    public KeyProbe(IRoundKeyboard? keyboard, int[] physicalKeys, int gapMs = 100, AlternateKey alternate = default)
    {
        if (physicalKeys.Length is < 1 or > Core.Play.PlayChart.MaxLanes)
            throw new ArgumentOutOfRangeException(nameof(physicalKeys), "issue.keys.count");
        lanes = new KeyHistory[physicalKeys.Length];
        Exercises = new(lanes.Length, System.Diagnostics.Stopwatch.Frequency, gapMs);
        for (int i = 0; i < lanes.Length; i++) lanes[i] = new();
        this.keyboard = keyboard;
        RawMask = keyboard?.Begin(physicalKeys, raw, alternate) ?? 0;
    }

    public void Engine(LaneInput edge)
    {
        if ((uint)edge.Lane >= lanes.Length || (RawMask & (1 << edge.Lane)) != 0) return;
        Drain(edge.Timestamp);
        Apply(edge);
    }

    public bool TryUpdate(long through, out int changed)
    {
        changed = 0;
        if (RawMask != 0 && (!keyboard!.Connected || raw.Overflowed)) return false;
        Drain(through);
        changed = dirty;
        dirty = 0;
        return true;
    }

    private void Drain(long through)
    {
        if (RawMask == 0) return;
        while (raw.TryRead(through, out var edge)) Apply(edge);
    }

    private void Apply(LaneInput edge)
    {
        var lane = lanes[edge.Lane];
        if (lane.Down == edge.Down) return;
        lane.Record(edge);
        LastEdge = Math.Max(LastEdge, edge.Timestamp);
        dirty |= 1 << edge.Lane;
        Held += edge.Down ? 1 : -1;
        if (edge.Down) Presses++;
        Peak = Math.Max(Peak, Held);
        Exercises.Observe(edge, lane, Held);
    }

    public void Dispose() => keyboard?.End();
}
