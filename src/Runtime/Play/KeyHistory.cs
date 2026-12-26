namespace YokkoNeko.Runtime.Play;

// The graph is bounded independently of the totals. A zero-tick gap is valid.
public sealed class KeyHistory
{
    private readonly (long Start, long End)[] strokes = new (long, long)[128];
    public int Count { get; private set; }
    public bool Down { get; private set; }
    public long Hold { get; private set; } = -1;
    public long Gap { get; private set; } = -1;
    public long ShortestGap { get; private set; } = -1;
    public int Stored => Math.Min(Count, strokes.Length);
    public (long Start, long End) Recent(int offset) => strokes[(Count - 1 - offset) % strokes.Length];

    internal void Record(LaneInput edge)
    {
        Down = edge.Down;
        if (Down)
        {
            if (Count != 0)
            {
                Gap = edge.Timestamp - Recent(0).End;
                if (ShortestGap < 0 || Gap < ShortestGap) ShortestGap = Gap;
            }
            strokes[Count++ % strokes.Length] = (edge.Timestamp, -1);
        }
        else
        {
            strokes[(Count - 1) % strokes.Length].End = edge.Timestamp;
            Hold = edge.Timestamp - Recent(0).Start;
        }
    }
}
