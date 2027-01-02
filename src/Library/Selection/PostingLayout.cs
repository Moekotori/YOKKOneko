namespace YokkoNeko.Library.Selection;

// Search pages have local bit positions. Inserting a difficulty can move an
// entire suffix by one bit without changing any of its indexed text.
internal readonly record struct PostingLayout(int First, int Count, PostingPage? Cached)
{
    private const int Size = 2048;

    public static IEnumerable<PostingLayout> Plan(IndexedChart[] charts, IndexedChart[]? old,
        PostingLayout[]? pages, CancellationToken token)
    {
        var starts = new Dictionary<LibraryFile, PostingLayout>(ReferenceEqualityComparer.Instance);
        if (old != null && pages != null)
            foreach (var page in pages)
                if (page.Count >= Size / 2)
                    starts.TryAdd(old[page.First].File, page);

        int next = 0;
        for (int i = 0; starts.Count > 0 && i < charts.Length; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            if (!starts.TryGetValue(charts[i].File, out var match) || match.Count > charts.Length - i) continue;
            int j = 0;
            while (j < match.Count && SameText(charts[i + j], old![match.First + j])) j++;
            if (j != match.Count) continue;
            while (next < i)
            {
                int count = Math.Min(Size, i - next);
                yield return new(next, count, null);
                next += count;
            }
            yield return match with { First = i };
            next = i + match.Count;
            i = next - 1;
        }
        while (next < charts.Length)
        {
            int count = Math.Min(Size, charts.Length - next);
            yield return new(next, count, null);
            next += count;
        }
    }

    // Duplicate merging can produce new objects for an unchanged search row.
    // Compare exactly the inputs to SongPostings.Fill, including online IDs.
    private static bool SameText(IndexedChart a, IndexedChart b)
    {
        if (ReferenceEquals(a, b) || ReferenceEquals(a.Metadata, b.Metadata)) return true;
        var x = a.Metadata;
        var y = b.Metadata;
        if (x.Keys != y.Keys || (x.Osu == null) != (y.Osu == null) ||
            x.BeatmapId != y.BeatmapId || x.BeatmapSetId != y.BeatmapSetId) return false;
        var left = new SongText(a);
        var right = new SongText(b);
        while (left.MoveNext())
            if (!right.MoveNext() || left.Current != right.Current) return false;
        return true;
    }

    public void Intersect(ulong[] bits, int column, int alternative, Span<ulong> scratch)
    {
        int block = First >> 6, shift = First & 63;
        int length = (Count + 63) >> 6;
        if (shift == 0 && (Count & 63) == 0)
        {
            Cached!.Intersect(bits.AsSpan(block, length), column, alternative);
            return;
        }
        var local = scratch[..length];
        local.Fill(ulong.MaxValue);
        Cached!.Intersect(local, column, alternative);
        // Clear rejected rows only. Neighbouring pages can share both boundary words.
        for (int i = 0; i < length; i++)
        {
            ulong rejected = ~local[i];
            if (i == length - 1) rejected &= ulong.MaxValue >> (-Count & 63);
            bits[block + i] &= ~(rejected << shift);
            if (shift != 0 && block + i + 1 < bits.Length)
                bits[block + i + 1] &= ~(rejected >> (64 - shift));
        }
    }
}
