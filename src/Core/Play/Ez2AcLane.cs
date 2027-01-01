namespace YokkoNeko.Core.Play;

// A FNEX head settles immediately. Only the bodies remain on the lane. A missed
// head can still be re-gripped, and simultaneous layers share the same key.
internal sealed class Ez2AcLane
{
    private readonly struct Body(int index, Note note, double period)
    {
        public readonly int Index = index, End = note.EndMs;
        private readonly double step = period / 4;
        private readonly int start = note.StartMs;
        private readonly double limit = note.EndMs - .5;

        // Count ticks strictly before the edge. The head fixes the BPM for this
        // whole LN. Even a sub-division shorter than one tick earns a final pulse.
        public int Before(double time)
        {
            if (start + step >= limit) return time > limit ? 1 : 0;
            double until = Math.Min(time, limit);
            if (until <= start + step) return 0;
            int n = (int)((until - start) / step);
            // Compare in absolute chart time, including fractional BPM boundaries.
            return start + n * step >= until ? n - 1 : n;
        }
    }

    private readonly Body[] bodies;
    private readonly int[]? settled;
    private int revision, count, firstEnd = int.MaxValue, lastEnd = int.MinValue;
    private int blockedFrom = int.MaxValue;
    private bool down;
    private double since, gripAt;
    private Grade shared;
    public bool Active => count != 0;
    public int LastEnd => lastEnd;
    public bool Holding => Active && down && bodies[0].Index < blockedFrom;
    public int FirstVisible => Active ? bodies[0].Index : Reached;
    public int HeldEnd => Holding ? Math.Min(blockedFrom, bodies[count - 1].Index + 1) : FirstVisible;
    public LaneVisibility Visibility => settled == null ? default : new(settled, revision, -1);
    public int Reached { get; private set; }
    public int NewFrom { get; private set; }

    public Ez2AcLane(ReadOnlySpan<Note> lane, double early)
    {
        // An early strike can start the next LN while the last one is still
        // earning pulses. Bound storage by that overlap, even for dense stacks.
        int first = 0, capacity = 0, inRange = 0;
        bool canSkip = false;
        for (int i = 0; i < lane.Length; i++)
        {
            while (first < i && lane[first].EndMs <= lane[i].StartMs - early)
            {
                if (lane[first].IsHold && lane[first].Kind == NoteKind.Normal) inRange--;
                first++;
            }
            if (lane[i].Kind != NoteKind.Normal) continue;
            if (inRange != 0) canSkip = true;
            if (lane[i].IsHold) capacity = Math.Max(capacity, ++inRange);
        }
        bodies = new Body[capacity];
        // A struck tap or finished inner LN must not reappear behind a longer sustain.
        if (canSkip) settled = new int[lane.Length];
    }

    public void ClearHits() => NewFrom = Reached;

    public void Begin(int first, Grade grade, bool held, double at)
    {
        if (!Active) Reached = first;
        NewFrom = Reached;
        shared = grade;
        if (Active && grade == Grade.Miss)
        {
            // The press may pick up a previous LN, but an early FAIL does not
            // connect the newly judged body until another physical press.
            blockedFrom = Reached;
            return;
        }
        Grip(held, at);
    }

    public void Grip(bool held, double at)
    {
        down = held;
        blockedFrom = int.MaxValue;
        gripAt = at;
        // A release at a tick excludes it. A press at the same tick cannot earn it either.
        since = Math.BitIncrement(at);
    }

    // Connected layers share a press. A released key leaves later heads playable.
    public double Deadline(ReadOnlySpan<Note> notes, double timeout)
    {
        if (Reached == notes.Length || notes[Reached].StartMs >= lastEnd) return firstEnd;
        int start = notes[Reached].StartMs;
        return Math.Min(firstEnd, Holding && shared != Grade.Miss ? Math.Max(start, gripAt) :
            Math.BitIncrement(start + timeout));
    }

    public Grade Cover(in Note note, ChartTiming timing, double at)
    {
        if (note.IsHold && note.EndMs > at)
        {
            bodies[count++] = new(Reached, note, timing.PeriodAt(note.StartMs));
            firstEnd = Math.Min(firstEnd, note.EndMs);
            lastEnd = Math.Max(lastEnd, note.EndMs);
        }
        else if (Active && settled != null) settled[Reached] = ++revision;
        Reached++;
        if (shared == Grade.Miss || !down)
        {
            NewFrom = Reached;
            return Grade.Miss;
        }
        return HeadGrade(note, shared);
    }

    public static Grade HeadGrade(in Note note, Grade grade) =>
        note.IsHold && grade == Grade.Great ? Grade.Perfect : grade;

    public int Advance(double at)
    {
        if (!Holding || since >= at) return 0;
        int ticks = 0;
        for (int i = 0; i < count && bodies[i].Index < blockedFrom; i++)
            ticks += bodies[i].Before(at) - bodies[i].Before(since);
        since = at;
        return ticks;
    }

    public bool Expire(double at)
    {
        if (at < firstEnd) return false;
        firstEnd = int.MaxValue;
        int retained = 0;
        for (int i = 0; i < count; i++)
        {
            if (bodies[i].End <= at)
            {
                if (retained > 0 && settled != null) settled[bodies[i].Index] = ++revision;
                continue;
            }
            firstEnd = Math.Min(firstEnd, bodies[i].End);
            bodies[retained++] = bodies[i];
        }
        count = retained;
        return true;
    }
}
