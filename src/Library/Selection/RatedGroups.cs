using System.Buffers;

namespace YokkoNeko.Library.Selection;

// A rating slider can publish several intermediate views. Only partially
// matched songs need a new difficulty list, and no result owns pooled memory.
internal static class RatedGroups
{
    public static SongGroup[] Filter(SongIndex index, SongGroup[] groups, Predicate<int> accept, CancellationToken token)
    {
        if (groups.Length == 0) return groups;
        var buffer = ArrayPool<SongGroup>.Shared.Rent(groups.Length);
        Span<int> kept = stackalloc int[32];
        int[]? large = null;
        int count = 0;
        bool unchanged = true;
        try
        {
            foreach (var group in groups)
            {
                token.ThrowIfCancellationRequested();
                var ids = group.Charts;
                if (ids.Length > kept.Length)
                {
                    var next = ArrayPool<int>.Shared.Rent(ids.Length);
                    if (large != null) ArrayPool<int>.Shared.Return(large);
                    kept = large = next;
                }
                int matches = 0;
                foreach (int id in ids)
                    if (accept(id)) kept[matches++] = id;
                if (matches != ids.Length) unchanged = false;
                if (matches != 0)
                    buffer[count++] = matches == ids.Length ? group : matches == 1 ? index.Single(kept[0]) :
                        group with { Charts = kept[..matches].ToArray() };
            }
            return unchanged ? groups : buffer.AsSpan(0, count).ToArray();
        }
        finally
        {
            Array.Clear(buffer, 0, count);
            ArrayPool<SongGroup>.Shared.Return(buffer);
            if (large != null) ArrayPool<int>.Shared.Return(large);
        }
    }

    public static SongGroup[] Separate(SongIndex index, SongGroup[] groups, CancellationToken token)
    {
        int count = 0;
        foreach (var group in groups) count += group.Charts.Length;
        if (count == groups.Length) return groups;
        var rows = new SongGroup[count];
        int next = 0;
        foreach (var group in groups)
        {
            token.ThrowIfCancellationRequested();
            foreach (int id in group.Charts)
                rows[next++] = index.Single(id);
        }
        return rows;
    }
}
