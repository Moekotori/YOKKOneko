namespace YokkoNeko.Core.Play;

// Etterna and StepMania select the closest row, not necessarily the first unresolved row.
// Keep skipped notes playable until their own deadline. Only unstacked lanes use
// this index. A stacked lane follows the chart's shared physical press contract.
internal sealed class EtternaLane
{
    // A note is settled once. An ordinal lets an already-published frame ignore
    // later hits without copying the lane or making the renderer lock the judge.
    private readonly int[] settled;
    private int revision;
    private readonly int[] mines;
    private int first, nextMine;
    private double expiry;
    public int Sustain { get; private set; } = -1;
    public int FirstVisible => Sustain < 0 ? first : Math.Min(first, Sustain);
    public int DueIndex { get; private set; }

    public EtternaLane(ReadOnlySpan<Note> notes)
    {
        settled = new int[notes.Length];
        int count = 0;
        foreach (ref readonly var note in notes)
            if (note.Kind == NoteKind.Mine) count++;
        mines = new int[count];
        for (int i = 0, j = 0; i < notes.Length; i++)
            if (notes[i].Kind == NoteKind.Mine) mines[j++] = i;
    }

    public LaneVisibility Visibility => new(settled, revision, Sustain);

    public int Closest(ReadOnlySpan<Note> notes, double time, bool down, JudgementRules rules)
    {
        int selected = -1;
        double best = double.PositiveInfinity;
        double early = Math.Max(rules.Windows.Early, rules.Mine.Early);
        // Integer starts in a non-overlapping lane bound this search by the active window.
        for (int i = first; i < notes.Length; i++)
        {
            ref readonly var note = ref notes[i];
            if (time < note.StartMs - early) break;
            if (settled[i] != 0 || down == (note.Kind == NoteKind.Lift)) continue;
            if (note.Kind == NoteKind.Mine)
            {
                if (time < note.StartMs - rules.Mine.Early || time > note.StartMs + rules.Mine.Late) continue;
            }
            else if (time < note.StartMs - rules.Windows.Early || time > note.StartMs + rules.Windows.Late)
                continue;
            double distance = Math.Abs(time - note.StartMs);
            if (distance <= best)
            {
                selected = i;
                best = distance;
            }
            if (note.StartMs >= time) break;
        }
        return selected;
    }

    // A closer tap can win the press inside a mine's late window. The new key
    // state must not be applied retroactively to rows that already passed.
    public int AvoidPassedMines(ReadOnlySpan<Note> notes, double time)
    {
        int count = 0;
        while (nextMine < mines.Length && notes[mines[nextMine]].StartMs < time)
        {
            Settle(mines[nextMine]);
            count++;
        }
        return count;
    }

    public void Settle(int index)
    {
        settled[index] = ++revision;
        while (first < settled.Length && settled[first] != 0) first++;
        while (nextMine < mines.Length && settled[mines[nextMine]] != 0) nextMine++;
    }

    public void Start(int index, double time, bool roll, JudgementRules rules)
    {
        Sustain = index;
        expiry = roll ? time + rules.RollMs : double.PositiveInfinity;
    }

    public void Grip(bool down, double time, JudgementRules rules) =>
        expiry = down ? double.PositiveInfinity : Math.Min(expiry, time + rules.HoldGraceMs);

    public void End() => Sustain = -1;

    // A missed tap can expire after a later mine or even a short hold's tail.
    public double Deadline(ReadOnlySpan<Note> notes, bool down, JudgementRules rules)
    {
        DueIndex = first;
        double due = first < notes.Length ? Math.BitIncrement(notes[first].StartMs + rules.LateTimeout)
            : double.PositiveInfinity;
        if (nextMine < mines.Length)
        {
            int index = mines[nextMine];
            double mine = down ? notes[index].StartMs : Math.BitIncrement(notes[index].StartMs + rules.Mine.Late);
            if (mine < due) { due = mine; DueIndex = index; }
        }
        if (Sustain >= 0)
        {
            double tail = Math.Min(notes[Sustain].EndMs, Math.BitIncrement(expiry));
            if (tail <= due) { due = tail; DueIndex = Sustain; }
        }
        return due;
    }
}
