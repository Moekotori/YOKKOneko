using System.Buffers;
using System.Numerics;

namespace YokkoNeko.Library.Selection;

// Each column is a bit per difficulty. Keep ASCII letters and letter pairs collision-free
// so the first keystrokes can be answered without scanning every matching chart.
internal sealed class SongPostings
{
    private const int Letters = 26, Singles = Letters + 128, Pairs = Letters * Letters + 256, Online = 128;
    private const int Columns = Singles + Pairs + Online;
    private readonly int blocks;
    private readonly PostingLayout[] pages;
    private readonly IndexedChart[] source;
    public int ReusedRows { get; }
    private readonly SongFacets facets;
    private readonly SongNumbers numbers;
    private readonly ulong tail;

    public SongPostings(IndexedChart[] charts, CancellationToken token, SongPostings? previous = null)
    {
        source = charts;
        blocks = (charts.Length + 63) >> 6;
        tail = ulong.MaxValue >> (-charts.Length & 63);
        numbers = new(charts);
        facets = new(blocks);
        pages = PostingLayout.Plan(charts, previous?.source, previous?.pages, token).ToArray();
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            facets.Add(charts[i], i >> 6, 1UL << i);
        }
        // All writes for 64 neighbouring difficulties stay in one small row.
        var buffer = ArrayPool<ulong>.Shared.Rent(Columns * Math.Min(blocks, PostingPage.Blocks));
        try
        {
            for (int page = 0; page < pages.Length; page++)
            {
                var layout = pages[page];
                if (layout.Cached != null)
                {
                    ReusedRows += layout.Count;
                    continue;
                }
                int count = (layout.Count + 63) >> 6;
                var slice = charts.AsSpan(layout.First, layout.Count);
                var rows = buffer.AsSpan(0, count * Columns);
                rows.Clear();
                for (int j = 0; j < count; j++)
                {
                    token.ThrowIfCancellationRequested();
                    Fill(slice, j, rows.Slice(j * Columns, Columns));
                }
                pages[page] = layout with { Cached = new(rows, Columns) };
            }
        }
        finally { ArrayPool<ulong>.Shared.Return(buffer); }
    }

    private static void Fill(ReadOnlySpan<IndexedChart> charts, int block, Span<ulong> row)
    {
        int end = Math.Min((block + 1) * 64, charts.Length);
        for (int i = block * 64; i < end; i++)
        {
            var chart = charts[i];
            var m = chart.Metadata;
            ulong bit = 1UL << i;
            if (m.Osu != null)
            {
                if (m.BeatmapId is int id) row[OnlineId(id)] |= bit;
                if (m.BeatmapSetId is int set) row[OnlineId(set)] |= bit;
            }
            foreach (string? text in new SongText(chart))
                if (!string.IsNullOrEmpty(text)) Add(text, row, bit);
            Add(SongText.Width(m.Keys ?? 0), row, bit, whole: true);
        }
    }

    private static int OnlineId(int id) => Singles + Pairs + (int)(unchecked((uint)id * 2654435761u) >> 25);
    private static int Single(int c) => (uint)(c - 'A') < Letters ? c - 'A' : Letters + (c & 127);
    private static int Pair(int a, int b) => (uint)(a - 'A') < Letters && (uint)(b - 'A') < Letters
        ? Singles + (a - 'A') * Letters + b - 'A'
        : Singles + Letters * Letters + ((a * 101 ^ b * 31) & 255);
    // Surrogate pairs can have case mappings outside the BMP. Collapsing their
    // code units is conservative, including for a search ending mid-pair.
    private static int Fold(char c)
    {
        if (char.IsAscii(c)) return (uint)(c - 'a') <= 25 ? c - 32 : c;
        if (char.IsSurrogate(c)) return 0;
        // OrdinalIgnoreCase keeps non-ASCII letters such as long s (ſ) distinct from ASCII.
        char upper = char.ToUpperInvariant(c);
        return char.IsAscii(upper) ? c : upper;
    }

    private static bool Exact(SongTerm term) => term.Field is "keys" or "format" or "scratch" ||
        term.Plain && term.Text.Length switch
    {
        1 => char.IsAsciiLetter(term.Text[0]),
        2 => char.IsAsciiLetter(term.Text[0]) && char.IsAsciiLetter(term.Text[1]),
        _ => false
    };

    private static void Add(string text, Span<ulong> row, ulong bit, bool whole = false)
    {
        int last = -1;
        foreach (char c in text)
        {
            int value = Fold(c);
            // Widths match as whole tokens. Index their first digit and pairs,
            // without claiming that "4k" alone satisfies a search for "k".
            if (!whole || last < 0) row[Single(value)] |= bit;
            if (last >= 0) row[Pair(last, value)] |= bit;
            last = value;
        }
    }

    public Candidates Select(SongTerm[] terms, int keys, CancellationToken token, out SongTerm[] remaining)
    {
        var bits = ArrayPool<ulong>.Shared.Rent(blocks);
        try
        {
            var width = facets.Width(keys);
            if (keys != 0 && width == null)
            {
                bits.AsSpan(0, blocks).Clear();
                remaining = [];
                return new(bits, blocks, false);
            }
            if (width != null) width.CopyTo(bits, 0);
            else
            {
                bits.AsSpan(0, blocks).Fill(ulong.MaxValue);
                bits[blocks - 1] = tail;
            }
            foreach (ref readonly var term in terms.AsSpan())
            {
                token.ThrowIfCancellationRequested();
                if (term.Field is "keys" or "format" or "scratch")
                    facets.Intersect(term, bits.AsSpan(0, blocks));
                else if (term.Plain || term.Op is "=" or "==" &&
                    term.Field is "title" or "artist" or "mapper" or "diff" or "tag" or "source")
                {
                    // Named fields share the text index but always require a field-specific check.
                    string text = term.ValueText ?? term.Text;
                    // A bare positive number can also match either online ID.
                    int alternative = term.Plain && term.Number > 0 ? OnlineId((int)term.Number) : -1;
                    int previous = Fold(text[0]);
                    Intersect(bits, Single(previous), alternative);
                    for (int i = 1; i < Math.Min(32, text.Length); i++)
                    {
                        int current = Fold(text[i]);
                        Intersect(bits, Pair(previous, current), alternative);
                        previous = current;
                    }
                }
                else if (term.Op is "=" or "==" && term.Number is >= int.MinValue and <= int.MaxValue)
                {
                    int value = (int)Math.Round(term.Number);
                    if (term.Field is "id" or "set") Intersect(bits, OnlineId(value));
                }
            }
            remaining = numbers.Apply(terms, bits.AsSpan(0, blocks), token);
            if (remaining.Length == 1 && Exact(remaining[0])) remaining = [];
            else if (remaining.Length > 1 && Array.Exists(remaining, Exact))
                remaining = Array.FindAll(remaining, static t => !Exact(t));
            var confirmed = remaining is [{ Plain: true } word] ? facets.ConfirmedText(word.Text) : null;
            if (confirmed != null && bits.AsSpan(0, blocks).SequenceEqual(confirmed)) remaining = [];
            bool unfiltered = remaining.Length == 0 && (keys == 0
                ? bits[blocks - 1] == tail && !bits.AsSpan(0, blocks - 1).ContainsAnyExcept(ulong.MaxValue)
                : bits.AsSpan(0, blocks).SequenceEqual(width));
            return new(bits, blocks, unfiltered, confirmed);
        }
        catch
        {
            ArrayPool<ulong>.Shared.Return(bits);
            throw;
        }
    }

    private void Intersect(ulong[] bits, int column, int alternative = -1)
    {
        Span<ulong> scratch = stackalloc ulong[PostingPage.Blocks];
        foreach (var page in pages) page.Intersect(bits, column, alternative, scratch);
    }

    internal readonly struct Candidates(ulong[]? bits, int blocks, bool unfiltered, ulong[]? confirmed = null) : IDisposable
    {
        public bool MatchesAllForKeys => unfiltered;
        public bool Indexed => bits != null;
        public bool Confirmed(int id) => confirmed != null && (confirmed[id >> 6] & (1UL << id)) != 0;
        public bool Contains(int id) => bits == null || (bits[id >> 6] & (1UL << id)) != 0;

        public int Next(int start)
        {
            if (bits == null) return start;
            int block = start >> 6;
            if (block >= blocks) return int.MaxValue;
            ulong remaining = bits[block] & (ulong.MaxValue << start);
            while (remaining == 0)
            {
                if (++block == blocks) return int.MaxValue;
                remaining = bits[block];
            }
            return (block << 6) + BitOperations.TrailingZeroCount(remaining);
        }

        public void Dispose()
        {
            if (bits != null) ArrayPool<ulong>.Shared.Return(bits);
        }
    }
}
