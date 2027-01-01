namespace YokkoNeko.Core.Play;

// One immutable interval tree per lane and scroll group. Each subtree is stored
// at its median in position order. Time order is retained in the note indices.
internal sealed class ScrollIndex
{
    private struct Entry(int index, ScrollExtent span)
    {
        public readonly int Index = index;
        public readonly ScrollExtent Span = span;
        public ScrollPoint Max = span.Max;
        public int First = index, Last = index;

        public void Include(in Entry other)
        {
            if (other.Max.CompareTo(Max) > 0) Max = other.Max;
            First = Math.Min(First, other.First);
            Last = Math.Max(Last, other.Last);
        }
    }

    public int Group { get; }
    private readonly Entry[] items;
    private readonly int[] chronological;

    public static ScrollIndex[] Build(ReadOnlySpan<Note> notes, ChartTiming timing)
    {
        var buckets = new Dictionary<int, List<Entry>>();
        for (int i = 0; i < notes.Length; i++)
        {
            ref readonly var note = ref notes[i];
            int group = note.ScrollGroup;
            if (!buckets.TryGetValue(group, out var list)) buckets[group] = list = [];
            var range = timing.Extent(note.ScrollStartMs, note.ScrollEndMs, group);
            list.Add(new(i, range));
        }
        return buckets.Select(pair => new ScrollIndex(pair.Key, pair.Value)).ToArray();
    }

    private ScrollIndex(int group, List<Entry> entries)
    {
        Group = group;
        items = entries.ToArray();
        chronological = entries.Select(e => e.Index).ToArray();
        Array.Sort(items, static (a, b) =>
        {
            int order = a.Span.Min.CompareTo(b.Span.Min);
            return order != 0 ? order : a.Index.CompareTo(b.Index);
        });
        BuildTree(0, items.Length);
    }

    private Entry BuildTree(int lo, int hi)
    {
        int mid = (lo + hi) / 2;
        ref var node = ref items[mid];
        if (lo < mid) node.Include(BuildTree(lo, mid));
        if (mid + 1 < hi) node.Include(BuildTree(mid + 1, hi));
        return node;
    }

    public void Query(int cursor, ScrollPoint origin, ScrollBounds window, double scale, Span<int> output, ref int written)
    {
        // At SSF=0 even a spatially shuffled group is a single stack. Find its
        // next head in time order without visiting every unjudged object.
        if (scale == 0)
        {
            int index = Array.BinarySearch(chronological, cursor);
            if (index < 0) index = ~index;
            if (index < chronological.Length) output[written++] = chronological[index];
            return;
        }
        Visit(0, items.Length, cursor, origin, window, Math.Abs(scale), output, ref written);
    }

    private void Visit(int lo, int hi, int cursor, ScrollPoint origin, ScrollBounds window, double scale, Span<int> output, ref int written)
    {
        int mid = (lo + hi) / 2;
        ref readonly var node = ref items[mid];
        if (node.Last < cursor) return;
        double min = items[lo].Span.Min - origin, max = node.Max - origin;
        if (min > window.Max || max < window.Min) return;
        // Stops can superimpose thousands of objects. Once an
        // entire unplayed subtree collapses to one spot, keep its nearest note.
        if (hi - lo > 16 && node.First >= cursor && (max - min) * scale < .01 &&
            min >= window.Min && max <= window.Max)
        {
            output[written++] = node.First;
            return;
        }
        if (node.Index >= cursor && node.Span.Min - origin <= window.Max && node.Span.Max - origin >= window.Min)
            output[written++] = node.Index;
        if (lo < mid) Visit(lo, mid, cursor, origin, window, scale, output, ref written);
        if (mid + 1 < hi) Visit(mid + 1, hi, cursor, origin, window, scale, output, ref written);
    }
}
