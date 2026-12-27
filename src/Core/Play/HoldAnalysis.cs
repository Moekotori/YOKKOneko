namespace YokkoNeko.Core.Play;

// The head and release samples describe actual edges. Drops, synthetic tails,
// resume masks and LN ticks never invent millisecond offsets.
public sealed class HoldAnalysis
{
    internal HoldSpans? Spans { private get; set; }
    private int interrupted, dropped;
    public TimingDistribution Press { get; } = new();
    public TimingDistribution Release { get; } = new();
    public int MissedHeads { get; private set; }
    public int MissedTails { get; private set; }
    public int EarlyDrops { get; private set; }
    public int Regrips { get; private set; }
    public int InsideTaps { get; private set; }
    public int InsideErrors { get; private set; }

    internal void Begin(int lane)
    {
        interrupted &= ~(1 << lane);
        dropped &= ~(1 << lane);
    }

    internal void Grip(int lane)
    {
        if ((interrupted & (1 << lane)) == 0) return;
        Regrips++;
        interrupted &= ~(1 << lane);
    }

    // A temporary release can be recovered inside a sustain grace period.
    // Count a broken body only once, however many times it was re-gripped.
    internal void Drop(int lane)
    {
        int bit = 1 << lane;
        if ((interrupted & bit) == 0 || (dropped & bit) != 0) return;
        dropped |= bit;
        EarlyDrops++;
    }

    internal void Lift(int lane, double error, double allowance, bool grace)
    {
        if (error < -allowance)
        {
            interrupted |= 1 << lane;
            if (!grace) Drop(lane);
        }
        else Release.Sample(error);
    }

    internal void Record(in Note note, bool tail, bool mistake)
    {
        if (note.Kind != NoteKind.Normal) return;
        if (note.IsHold)
        {
            if (tail && mistake) MissedTails++;
            if (!tail && mistake) MissedHeads++;
        }
        else if (Spans?.Contains(note.StartMs) == true)
        {
            InsideTaps++;
            if (mistake) InsideErrors++;
        }
    }
}
