namespace YokkoNeko.Core.Play;

// Strictly inside a long note. Touching holds must leave their common boundary
// free. Use authored times so a missed press cannot hide the surrounding taps.
internal sealed class HoldSpans
{
    private readonly (int Start, int End)[] spans;
    private readonly int count;

    internal HoldSpans(PlayChart chart)
    {
        spans = new (int, int)[chart.NormalHolds];
        int n = 0;
        for (int i = 0; i < chart.Keys; i++)
            foreach (ref readonly var note in chart.Lane(i))
                if (note.Kind == NoteKind.Normal && note.IsHold)
                    spans[n++] = (note.StartMs, note.EndMs);
        Array.Sort(spans);
        for (int i = 0; i < spans.Length; i++)
        {
            var span = spans[i];
            if (count == 0 || spans[count - 1].End <= span.Start) spans[count++] = span;
            else spans[count - 1].End = Math.Max(spans[count - 1].End, span.End);
        }
    }

    internal bool Contains(int at)
    {
        int lo = 0, hi = count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (spans[mid].Start < at) lo = mid + 1;
            else hi = mid;
        }
        return lo > 0 && spans[lo - 1].End > at;
    }
}
