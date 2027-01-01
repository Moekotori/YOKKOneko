namespace YokkoNeko.Core.Play;

// Only allocated on lanes with overlapping normal notes. The lane stays in
// head order for drawing and key sounds. Releases can occur in a different order.
internal sealed class StackedLane(int capacity)
{
    private readonly PriorityQueue<int, int> tails = new(capacity);

    private int start, end;
    public int Reached { get; private set; }
    public int NewFrom { get; private set; }
    public bool Active => tails.Count > 0;
    public int LastEnd => end;
    public int NextEnd => tails.TryPeek(out _, out int time) ? time : int.MaxValue;
    public bool AtLastHold => end > start && NextEnd == end;

    public bool Begin(ReadOnlySpan<Note> notes, int first, double through)
    {
        ref readonly var head = ref notes[first];
        if (first + 1 >= notes.Length ||
            !PlayChart.SharesPress(head.StartMs, head.EndMs, notes[first + 1].StartMs)) return false;
        start = head.StartMs;
        end = head.EndMs;
        Reached = first + 1;
        tails.Enqueue(first, end);
        Cover(notes, through);
        NewFrom = first;
        return true;
    }

    // Return each covered head to the presentation layer exactly once, including
    // taps crossed between two ticks. A release cancels the unstarted suffix.
    public void Cover(ReadOnlySpan<Note> notes, double through)
    {
        NewFrom = Reached;
        if (!Active) return;
        // Only enqueue reached heads. Repeated early releases must not rescan
        // a long chain of future holds on the input path.
        while (Reached < notes.Length && notes[Reached].StartMs <= through &&
            PlayChart.SharesPress(start, end, notes[Reached].StartMs))
        {
            int tail = notes[Reached].EndMs;
            end = Math.Max(end, tail);
            tails.Enqueue(Reached++, tail);
        }
    }

    public int Pop() => tails.Dequeue();
}
