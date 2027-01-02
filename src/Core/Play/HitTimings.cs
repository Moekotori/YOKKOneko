namespace YokkoNeko.Core.Play;

public enum TimingEdge { Press, Lift, Tail }

// Signed chart milliseconds, taken at the input edge, even when scoring is deferred.
public readonly record struct HitTiming(double TimeMs, double ErrorMs, Grade Grade, TimingEdge Edge, bool Scratch)
{
    // When the BPM changes, scale the mark by the actual window of this input.
    public double DynamicLimitMs { get; init; }
    public int Lane { get; init; }
    public double PlaybackErrorMs { get; init; }
}

// Optional history for a live round. One physical strike can settle many stacked
// notes, and one frame can contain several strikes on the same lane.
public sealed class HitTimings(PlayChart? chart = null)
{
    public OffsetSeries? Offsets { get; } = chart == null ? null : new(chart);
    // Keep the raw chart-ms marks intact for the timing rail. UR describes
    // real playing time, so normalise each successful edge at its own rate.
    private readonly TimingDistribution playback = new();
    public double PlaybackRate { get; set; } = 1;
    public double UnstableRate => playback.UnstableRate;
    public const int Capacity = 64;
    private readonly HitTiming[] entries = new HitTiming[Capacity];
    public int Total { get; private set; }

    // A tail and lift can share an edge. The global result can also be a
    // forced miss on an earlier note, even when this strike was successful.
    public bool TryGetHitSince(int previousTotal, out HitTiming hit)
    {
        int first = Math.Max(previousTotal, Math.Max(0, Total - Capacity));
        for (int i = Total - 1; i >= first; i--)
        {
            ref readonly var mark = ref entries[i % Capacity];
            if (mark.Grade == Grade.Miss) continue;
            hit = mark;
            return true;
        }
        hit = default;
        return false;
    }

    internal void Add(double at, in Note note, Grade grade, TimingEdge edge, bool scratch,
        HitWindow dynamicWindow = default, double? preciseTarget = null)
    {
        int target = edge == TimingEdge.Tail ? note.EndMs : note.StartMs;
        double center = preciseTarget ?? target;
        double error = at - center;
        // The expiry queue measures both sides from the rounded target. Move
        // the timing rail's origin to the source time without moving either edge.
        double fraction = center - target;
        double limit = error < 0 ? dynamicWindow.Early + fraction : dynamicWindow.Late - fraction;
        ref var hit = ref entries[Total % Capacity];
        hit = new(at, error, grade, edge, scratch)
            { DynamicLimitMs = limit, Lane = note.Lane, PlaybackErrorMs = error / PlaybackRate };
        if (grade != Grade.Miss) playback.Sample(hit.PlaybackErrorMs);
        Offsets?.Add(target, note, hit);
        Total++;
    }

    public void CopyRecent(Span<HitTiming> destination)
    {
        int count = Math.Min(destination.Length, Math.Min(Total, Capacity));
        int start = (Total - count) % Capacity;
        int first = Math.Min(count, Capacity - start);
        entries.AsSpan(start, first).CopyTo(destination);
        entries.AsSpan(0, count - first).CopyTo(destination[first..]);
    }
}
