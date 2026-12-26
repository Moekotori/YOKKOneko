using System.Buffers;
using System.Numerics;

namespace YokkoNeko.Library.Selection;

// Each column is a bit per difficulty. AND 64 candidates at a time, then let SongTerm
// check the real fields. Hash collisions, reversed pairs and cross-field hits are harmless.
internal sealed class SongPostings
{
    private const int Singles = 128, Pairs = 512, Online = 128;
    private const int Keys = Singles + Pairs + Online;
    private readonly int blocks;
    private readonly ulong[] columns;
    private readonly SongNumbers numbers;
    private readonly ulong tail;

    public SongPostings(IndexedChart[] charts, CancellationToken token)
    {
        blocks = (charts.Length + 63) >> 6;
        tail = ulong.MaxValue >> (-charts.Length & 63);
        numbers = new(charts);
        columns = new ulong[checked((Keys + 6) * blocks)];
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var chart = charts[i];
            var m = chart.Metadata;
            numbers.Add(i, m);
            int block = i >> 6;
            ulong bit = 1UL << i;
            columns[Width(m.Keys) * blocks + block] |= bit;
            if (m.Osu != null)
            {
                if (m.BeatmapId is int id) columns[OnlineId(id) * blocks + block] |= bit;
                if (m.BeatmapSetId is int set) columns[OnlineId(set) * blocks + block] |= bit;
            }
            foreach (string? text in new SongText(chart))
                if (!string.IsNullOrEmpty(text)) Add(text, block, bit);
            Add(SongText.Width(m.PlayKeys), block, bit);
            if (m.Keys == 5) Add("5k", block, bit);
        }
    }

    private static int Width(int? keys) => Keys + (keys switch
        { 4 => 0, 5 => 1, 7 => 2, 10 => 3, 14 => 4, _ => 5 });
    private static int OnlineId(int id) => Singles + Pairs + (int)(unchecked((uint)id * 2654435761u) >> 25);
    private static int Pair(int a, int b) => Singles + ((a * 101 ^ b * 31) & (Pairs - 1));
    // Surrogate pairs can have case mappings outside the BMP. Collapsing their
    // code units is conservative, including for a search ending mid-pair.
    private static int Fold(char c) => char.IsAscii(c) ? (uint)(c - 'a') <= 25 ? c - 32 : c :
        char.IsSurrogate(c) ? 0 : char.ToUpperInvariant(c);

    private void Add(string text, int block, ulong bit)
    {
        int last = -1;
        foreach (char c in text)
        {
            int value = Fold(c);
            columns[(value & (Singles - 1)) * blocks + block] |= bit;
            if (last >= 0) columns[Pair(last, value) * blocks + block] |= bit;
            last = value;
        }
    }

    public Candidates Select(SongTerm[] terms, int keys, CancellationToken token, out SongTerm[] remaining)
    {
        var bits = ArrayPool<ulong>.Shared.Rent(blocks);
        try
        {
            bits.AsSpan(0, blocks).Fill(ulong.MaxValue);
            bits[blocks - 1] = tail;
            if (keys == 4) Intersect(bits, Width(4));
            if (keys == 7) Intersect(bits, Width(7), Width(5));
            foreach (ref readonly var term in terms.AsSpan())
            {
                token.ThrowIfCancellationRequested();
                if (term.Plain)
                {
                    // A bare positive number can also match either online ID.
                    int alternative = term.Number > 0 ? OnlineId((int)term.Number) : -1;
                    int previous = Fold(term.Text[0]);
                    Intersect(bits, previous & (Singles - 1), alternative);
                    for (int i = 1; i < Math.Min(32, term.Text.Length); i++)
                    {
                        int current = Fold(term.Text[i]);
                        Intersect(bits, Pair(previous, current), alternative);
                        previous = current;
                    }
                }
                else if (term.Op is "=" or "==" && term.Number is >= int.MinValue and <= int.MaxValue)
                {
                    int value = (int)Math.Round(term.Number);
                    if (term.Field is "id" or "set") Intersect(bits, OnlineId(value));
                    if (term.Field == "keys") Intersect(bits, Width(value));
                }
            }
            remaining = numbers.Apply(terms, bits.AsSpan(0, blocks), token);
            return new(bits, blocks);
        }
        catch
        {
            ArrayPool<ulong>.Shared.Return(bits);
            throw;
        }
    }

    private void Intersect(ulong[] bits, int column, int alternative = -1)
    {
        int start = column * blocks;
        if (alternative < 0)
        {
            for (int i = 0; i < blocks; i++) bits[i] &= columns[start + i];
        }
        else
        {
            int other = alternative * blocks;
            for (int i = 0; i < blocks; i++) bits[i] &= columns[start + i] | columns[other + i];
        }
    }

    internal readonly struct Candidates(ulong[]? bits, int blocks) : IDisposable
    {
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
