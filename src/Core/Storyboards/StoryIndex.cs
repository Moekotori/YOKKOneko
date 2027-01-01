namespace YokkoNeko.Core.Storyboards;

// A median interval tree serves both sprite lifetimes and trigger windows.
// Bounds are inclusive for triggers. The view uses an exclusive lifetime end.
internal sealed class StoryIndex
{
    private struct Item(int id, double start, double end)
    {
        public readonly int Id = id;
        public readonly double Start = start, End = end;
        public double Maximum = end;
    }

    private readonly Item[] items;

    public StoryIndex(int count, Func<int, (double Start, double End)> bounds, Func<int, bool>? include = null)
    {
        int length = include == null ? count : Enumerable.Range(0, count).Count(include);
        items = new Item[length];
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            if (include != null && !include(i)) continue;
            var (start, end) = bounds(i);
            items[next++] = new(i, start, end);
        }
        Array.Sort(items, static (a, b) => a.Start.CompareTo(b.Start));
        if (length > 0) Build(0, length);
    }

    private double Build(int lo, int hi)
    {
        int mid = (lo + hi) >> 1;
        ref double max = ref items[mid].Maximum;
        if (lo < mid) max = Math.Max(max, Build(lo, mid));
        if (mid + 1 < hi) max = Math.Max(max, Build(mid + 1, hi));
        return max;
    }

    public int Find(double at, Span<int> result) => items.Length == 0 ? 0 : Visit(0, items.Length, at, result);

    private int Visit(int lo, int hi, double at, Span<int> result)
    {
        int mid = (lo + hi) >> 1;
        ref readonly var node = ref items[mid];
        if (result.IsEmpty || items[lo].Start > at || at > node.Maximum) return 0;
        int n = 0;
        if (at >= node.Start && at <= node.End) result[n++] = node.Id;
        if (lo < mid) n += Visit(lo, mid, at, result[n..]);
        if (mid + 1 < hi) n += Visit(mid + 1, hi, at, result[n..]);
        return n;
    }
}
