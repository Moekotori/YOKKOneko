namespace YokkoNeko.Core.Play;

public enum OffsetKind { All, Head, Tail }

// Compact, bounded record of physically judged edges. Time is the note's
// target on the chart clock, so out-of-order hits on chords stay aligned.
public readonly record struct OffsetPoint(int TargetMs, float ErrorMs, byte Lane, bool Tail, bool Miss, int ScrollGroup = 0)
{
    internal float ScrollFraction { get; init; }
    public bool Matches(int lane, OffsetKind kind) => (lane < 0 || lane == Lane) &&
        (kind == OffsetKind.All || kind == (Tail ? OffsetKind.Tail : OffsetKind.Head));
}

public sealed class OffsetSeries(PlayChart chart)
{
    // At most one head per object and one timed release per normal hold.
    private readonly OffsetPoint[] points = new OffsetPoint[chart.Count + chart.NormalHolds];
    public int StartMs { get; } = chart.StartMs;
    public int EndMs { get; } = chart.EndMs;
    public int Keys { get; } = chart.Keys;
    public int Count { get; private set; }
    public bool HasTails { get; private set; }
    public float PeakMs { get; private set; }
    public ReadOnlySpan<OffsetPoint> Points => points.AsSpan(0, Count);

    internal void Add(int target, in Note note, in HitTiming hit)
    {
        bool tail = hit.Edge == TimingEdge.Tail;
        HasTails |= tail;
        var error = (float)hit.ErrorMs;
        PeakMs = Math.Max(PeakMs, Math.Abs(error));
        points[Count++] = new(target, error, (byte)note.Lane, tail, hit.Grade == Grade.Miss, note.ScrollGroup)
            { ScrollFraction = (float)((tail ? note.ScrollEndMs : note.ScrollStartMs) - target) };
    }

    // Invoked only after a drag ends or the lane/edge selection changes.
    public TimingDistribution Statistics(int from, int to, int lane = -1, OffsetKind kind = OffsetKind.All)
    {
        if (to < from) (from, to) = (to, from);
        var stats = new TimingDistribution();
        foreach (ref readonly var point in Points)
            if (point.TargetMs >= from && point.TargetMs <= to && point.Matches(lane, kind))
                stats.Sample(point.ErrorMs);
        return stats;
    }
}
