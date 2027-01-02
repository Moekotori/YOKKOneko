using System.Buffers;

namespace YokkoNeko.Library.Selection;

// Collect once, then let the batch read by position. Pack membership can
// overlap, but ordinary song lists need no deduplication or bitset.
internal sealed class PendingRatings(int chartCount, bool deduplicate) : IDisposable
{
    private int[] ids = [];
    private ulong[]? seen;
    public int Count { get; private set; }
    public int this[int position] => ids[position];

    public void Add(int id)
    {
        if (deduplicate)
        {
            if (seen == null)
            {
                int blocks = (chartCount + 63) >> 6;
                seen = ArrayPool<ulong>.Shared.Rent(blocks);
                seen.AsSpan(0, blocks).Clear();
            }
            ulong mask = 1UL << (id & 63);
            ref ulong block = ref seen[id >> 6];
            if ((block & mask) != 0) return;
            block |= mask;
        }
        if (Count == ids.Length)
        {
            var next = ArrayPool<int>.Shared.Rent(Math.Max(32, Count * 2));
            if (Count > 0)
            {
                ids.CopyTo(next, 0);
                ArrayPool<int>.Shared.Return(ids);
            }
            ids = next;
        }
        ids[Count++] = id;
    }

    public void Dispose()
    {
        if (ids.Length != 0) ArrayPool<int>.Shared.Return(ids);
        if (seen != null) ArrayPool<ulong>.Shared.Return(seen);
        ids = [];
        seen = null;
        Count = 0;
    }
}
