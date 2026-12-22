namespace YokkoNeko.Core.Play;

// Only allocated on lanes with overlapping normal notes. The lane stays in
// head order for drawing and key sounds. Releases can occur in a different order.
internal sealed class StackedLane(int capacity)
{
    private readonly PriorityQueue<int, int> tails = new(capacity);

    public int First { get; private set; }
    public int After { get; private set; }
    public bool Active => tails.Count > 0;
    public int NextEnd => tails.TryPeek(out _, out int time) ? time : int.MaxValue;

    public bool Begin(ReadOnlySpan<Note> notes, int first)
    {
        int last = PlayChart.LastConnected(notes, first, out _);
        if (last == first) return false;
        First = first;
        After = last + 1;
        for (int i = first; i <= last; i++) tails.Enqueue(i, notes[i].EndMs);
        return true;
    }

    public int Pop() => tails.Dequeue();
}
