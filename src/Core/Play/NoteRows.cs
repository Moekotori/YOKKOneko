namespace YokkoNeko.Core.Play;

// Merge sorted, non-stacked columns in (start, lane) order. A row contains
// at most one note per column. Mines advance the cursor without adding heads.
internal ref struct NoteRows
{
    private readonly PlayChart chart;
    private readonly Span<int> cursors;
    private int next;

    internal NoteRows(PlayChart chart, Span<int> cursors)
    {
        this.chart = chart;
        this.cursors = cursors;
        cursors.Clear();
        next = chart.StartMs;
    }

    internal int Read(scoped Span<Note> row, CancellationToken token)
    {
        while (next != int.MaxValue)
        {
            token.ThrowIfCancellationRequested();
            int at = next, width = 0;
            next = int.MaxValue;
            for (int i = 0; i < cursors.Length; i++)
            {
                var lane = chart.Lane(i);
                int pos = cursors[i];
                if (pos == lane.Length) continue;
                if (lane[pos].StartMs == at)
                {
                    if (lane[pos].Kind != NoteKind.Mine) row[width++] = lane[pos];
                    cursors[i] = ++pos;
                    if (pos == lane.Length) continue;
                }
                next = Math.Min(next, lane[pos].StartMs);
            }
            if (width > 0) return width;
        }
        return 0;
    }
}
