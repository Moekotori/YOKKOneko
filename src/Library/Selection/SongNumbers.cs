using System.Numerics;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Browsing and text search need no double arrays. Build each numeric column
// only on its first comparison, and publish it only once fully populated.
internal sealed class SongNumbers(IndexedChart[] charts)
{
    private readonly double[]?[] columns = new double[7][];

    private static int Slot(string field) => field switch
    {
        "bpm" => 0, "length" => 1, "stars" => 2, "cs" => 3,
        "ar" => 4, "od" => 5, "hp" => 6,
        _ => -1
    };

    // One pass over metadata when a pasted query needs several cold columns.
    private void Populate(SongTerm[] terms, CancellationToken token)
    {
        var pending = new List<(Func<ChartMetadata, double?> Read, int Slot, double[] Values)>(columns.Length);
        int requested = 0;
        foreach (ref readonly var term in terms.AsSpan())
        {
            int slot = Slot(term.Field);
            if (slot < 0 || (requested & (1 << slot)) != 0 || Volatile.Read(ref columns[slot]) != null) continue;
            requested |= 1 << slot;
            pending.Add((term.NumberReader!, slot, new double[charts.Length]));
        }
        for (int start = 0; start < charts.Length; start += 256)
        {
            token.ThrowIfCancellationRequested();
            int end = Math.Min(start + 256, charts.Length);
            foreach (var (read, _, values) in pending)
                for (int i = start; i < end; i++) values[i] = read(charts[i].Metadata) ?? double.NaN;
        }
        foreach (var (_, slot, values) in pending)
            Interlocked.CompareExchange(ref columns[slot], values, null);
    }

    public SongTerm[] Apply(SongTerm[] terms, Span<ulong> bits, CancellationToken token)
    {
        int handled = 0;
        foreach (ref readonly var term in terms.AsSpan())
        {
            int slot = Slot(term.Field);
            if (slot < 0) continue;
            handled++;
            var values = Volatile.Read(ref columns[slot]);
            if (values == null)
            {
                // A rare title or ID can leave just a handful of candidates.
                // Keep the scalar checks instead of populating whole columns.
                int count = 0;
                foreach (ulong word in bits)
                {
                    count += BitOperations.PopCount(word);
                    if (count > charts.Length / 32) break;
                }
                if (count <= charts.Length / 32) return terms;
                Populate(terms, token);
                values = Volatile.Read(ref columns[slot])!;
            }
            for (int block = 0; block < bits.Length; block++)
            {
                if ((block & 63) == 0) token.ThrowIfCancellationRequested();
                ulong keep = bits[block];
                for (ulong mask = keep; mask != 0; mask &= mask - 1)
                {
                    int offset = BitOperations.TrailingZeroCount(mask);
                    if (!term.MatchesNumber(values[(block << 6) + offset]))
                        keep &= ~(1UL << offset);
                }
                bits[block] = keep;
            }
        }
        if (handled == 0) return terms;
        if (handled == terms.Length) return [];
        return Array.FindAll(terms, static term => Slot(term.Field) < 0);
    }
}
