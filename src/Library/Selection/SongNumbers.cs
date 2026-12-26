using System.Numerics;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Populate the common comparisons during the text pass. Only materialise the
// four osu!-specific stat columns if a player actually filters on them.
internal sealed class SongNumbers(IndexedChart[] charts)
{
    private readonly double[]?[] columns =
        [new double[charts.Length], new double[charts.Length], new double[charts.Length], new double[charts.Length],
            null, null, null, null];

    public void Add(int row, ChartMetadata metadata)
    {
        columns[0]![row] = metadata.Keys ?? double.NaN;
        columns[1]![row] = metadata.CommonBpm ?? metadata.InitialBpm ?? double.NaN;
        columns[2]![row] = SongTerm.LengthSeconds(metadata);
        columns[3]![row] = metadata.Osu?.StarRating ?? double.NaN;
    }

    private static int Slot(string field) => field switch
    {
        "keys" => 0, "bpm" => 1, "length" => 2, "stars" => 3,
        "cs" => 4, "ar" => 5, "od" => 6, "hp" => 7,
        _ => -1
    };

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
                values = new double[charts.Length];
                for (int i = 0; i < charts.Length; i++)
                {
                    if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                    values[i] = term.NumberAt(charts[i].Metadata);
                }
                Interlocked.CompareExchange(ref columns[slot], values, null);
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
