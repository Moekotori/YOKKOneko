using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Indexed once from the judge's physical edges. A seek can then show both
// past and upcoming hits without reading the running session's mutable history.
public sealed class ReplayOffsets
{
    private readonly OffsetPoint[][] lanes;
    public int Count { get; }

    public ReplayOffsets(OffsetSeries series)
    {
        Count = series.Count;
        lanes = new OffsetPoint[series.Keys][];
        Span<int> counts = stackalloc int[series.Keys];
        counts.Clear();
        foreach (ref readonly var mark in series.Points) counts[mark.Lane]++;
        for (int i = 0; i < lanes.Length; i++) lanes[i] = new OffsetPoint[counts[i]];
        counts.Clear();
        foreach (ref readonly var mark in series.Points) lanes[mark.Lane][counts[mark.Lane]++] = mark;
        // Closest-note windows and delayed releases can reorder targets.
        foreach (var lane in lanes)
            if (lane.Length > 1) Array.Sort(lane, static (a, b) => a.TargetMs.CompareTo(b.TargetMs));
    }

    public ReadOnlySpan<OffsetPoint> Between(int lane, double from, double to)
    {
        var marks = lanes[lane];
        if (to < from) return default;
        int start = Bound(marks, from, false);
        return marks.AsSpan(start, Bound(marks, to, true) - start);
    }

    private static int Bound(OffsetPoint[] marks, double time, bool inclusive)
    {
        int lo = 0, hi = marks.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            int at = marks[mid].TargetMs;
            if (at < time || (inclusive && at == time)) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
