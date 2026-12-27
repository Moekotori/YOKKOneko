using System.Buffers;

namespace YokkoNeko.Library.Selection;

// Keep one complete difficulty order per active rating projection. A pack or
// recent shelf can have its own tie order, so only flat library queries reuse it.
internal sealed class StarOrder(SongIndex index)
{
    private sealed record View(int Keys, SongGroup[] Rows);
    private View? current;

    // A fresh marker also rejects an in-flight sort started before invalidation.
    public void Invalidate() => Volatile.Write(ref current, new View(-1, []));

    public SongGroup[]? Cached(int keys) =>
        Volatile.Read(ref current) is { } view && view.Keys == keys ? view.Rows : null;

    public SongGroup[] Sort(SongGroup[] groups, SongStars stars, int keys, bool flat, bool complete,
        CancellationToken token)
    {
        var previous = Volatile.Read(ref current);
        if (flat && previous != null && (previous.Keys == 0 || previous.Keys == keys) &&
            groups.Length >= 128 && groups.Length * 16 >= previous.Rows.Length)
            return Subset(previous.Rows, groups, token);

        var rows = RatedGroups.Separate(index, groups, token);
        var sorted = rows.OrderBy(g =>
        {
            token.ThrowIfCancellationRequested();
            return stars.Value(g.Charts[0]) ?? double.PositiveInfinity;
        }).ThenBy(g => index.Charts[g.Charts[0]].Metadata.Title, StringComparer.OrdinalIgnoreCase).ToArray();
        token.ThrowIfCancellationRequested();
        if (flat && complete && (keys == 0 || previous?.Keys != 0))
            Interlocked.CompareExchange(ref current, new View(keys, sorted), previous);
        return sorted;
    }

    private SongGroup[] Subset(SongGroup[] ordered, SongGroup[] groups, CancellationToken token)
    {
        int blocks = (index.Charts.Length + 63) >> 6;
        var mask = ArrayPool<ulong>.Shared.Rent(blocks);
        try
        {
            mask.AsSpan(0, blocks).Clear();
            int count = 0;
            foreach (var group in groups)
            {
                token.ThrowIfCancellationRequested();
                foreach (int id in group.Charts) mask[id >> 6] |= 1UL << id;
                count += group.Charts.Length;
            }
            if (count == ordered.Length) return ordered;
            var result = new SongGroup[count];
            int next = 0;
            foreach (var row in ordered)
            {
                token.ThrowIfCancellationRequested();
                int id = row.Charts[0];
                if ((mask[id >> 6] & (1UL << id)) != 0) result[next++] = row;
            }
            return result;
        }
        finally { ArrayPool<ulong>.Shared.Return(mask); }
    }
}
