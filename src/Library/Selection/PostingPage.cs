using System.Numerics;

namespace YokkoNeko.Library.Selection;

// A page covers at most 64 words (4096 difficulties) per column. The mask
// locates nonzero words, which are contiguous in the order queries read them.
internal sealed class PostingPage
{
    public const int Blocks = 64;
    private readonly ulong[] present;
    private readonly int[] starts;
    private readonly ulong[] words;

    public PostingPage(ReadOnlySpan<ulong> rows, int columns)
    {
        present = new ulong[columns];
        starts = new int[columns];
        int count = 0;
        for (int offset = 0, block = 0; offset < rows.Length; offset += columns, block++)
        {
            var row = rows.Slice(offset, columns);
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] == 0) continue;
                present[i] |= 1UL << block;
                count++;
            }
        }

        words = new ulong[count];
        int next = 0;
        for (int column = 0; column < columns; column++)
        {
            starts[column] = next;
            for (ulong mask = present[column]; mask != 0; mask &= mask - 1)
                words[next++] = rows[BitOperations.TrailingZeroCount(mask) * columns + column];
        }
    }

    public void Intersect(Span<ulong> bits, int column, int alternative)
    {
        ulong mask = present[column];
        int next = starts[column];
        if (alternative >= 0)
        {
            // A positive number can also match an online ID.
            ulong second = present[alternative];
            int other = starts[alternative];
            for (int i = 0; i < bits.Length; i++)
            {
                ulong bit = 1UL << i;
                ulong a = (mask & bit) == 0 ? 0 : words[next++];
                ulong b = (second & bit) == 0 ? 0 : words[other++];
                bits[i] &= a | b;
            }
        }
        else if (mask == 0) bits.Clear();
        else if (mask == ulong.MaxValue)
        {
            for (int i = 0; i < bits.Length; i++) bits[i] &= words[next + i];
        }
        else
        {
            for (int i = 0; i < bits.Length; i++)
                bits[i] = (mask & (1UL << i)) == 0 ? 0 : bits[i] & words[next++];
        }
    }
}
