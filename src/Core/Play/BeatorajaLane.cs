namespace YokkoNeko.Core.Play;

// beatoraja's Combo policy can strike a later head and leave an earlier BAD
// playable. A frame sees only the settlements published at its revision.
internal sealed class BeatorajaLane
{
    private readonly int[] settled;
    private readonly int[] mines;
    private readonly bool scratch;
    private readonly HitWindows windows;
    private readonly JudgementRules rules;
    private int first, revision, mine, due, nextHead;
    private int previousHead = -1;
    private Grade head;
    private Grade? pendingRelease;
    public bool Released => pendingRelease.HasValue;
    public int Sustain { get; private set; } = -1;
    public int FirstVisible => Sustain < 0 ? first : Math.Min(first, Sustain);
    public LaneVisibility Visibility => new(settled, revision, Sustain);

    public static bool Supports(ReadOnlySpan<Note> notes)
    {
        foreach (ref readonly var note in notes)
            if (note.Kind is NoteKind.Roll or NoteKind.Lift) return false;
        return !notes.IsEmpty;
    }

    public BeatorajaLane(ReadOnlySpan<Note> notes, JudgementRules rules, bool scratch)
    {
        this.rules = rules;
        this.scratch = scratch;
        windows = scratch ? rules.ScratchWindows : rules.Windows;
        settled = new int[notes.Length];
        int count = 0;
        foreach (ref readonly var note in notes)
            if (note.Kind == NoteKind.Mine) count++;
        mines = new int[count];
        for (int i = 0, j = 0; i < notes.Length; i++)
            if (notes[i].Kind == NoteKind.Mine) mines[j++] = i;
        AdvanceHead(notes);
    }

    private void Settle(int index, ReadOnlySpan<Note> notes)
    {
        settled[index] = ++revision;
        while (first < settled.Length && settled[first] != 0) first++;
        if (index == nextHead) AdvanceHead(notes);
    }

    private void AdvanceHead(ReadOnlySpan<Note> notes)
    {
        while (nextHead < notes.Length)
        {
            if (notes[nextHead].Kind != NoteKind.Mine)
            {
                if (settled[nextHead] == 0) break;
                previousHead = nextHead;
            }
            nextHead++;
        }
    }

    private int Target(ReadOnlySpan<Note> notes, double time)
    {
        int target = -1;
        for (int i = nextHead; i < notes.Length; i++)
        {
            ref readonly var note = ref notes[i];
            if (time < note.StartMs - windows.Early) break;
            if (settled[i] != 0 || note.Kind == NoteKind.Mine) continue;
            if (target >= 0 && time < note.StartMs - windows.Good.Early) break;
            target = i;
            if (time <= note.StartMs + windows.Good.Late) break;
        }
        return target;
    }

    private int EmptyTarget(ReadOnlySpan<Note> notes, double time)
    {
        int result = previousHead >= 0 && rules.EmptyPress(time - notes[previousHead].StartMs, scratch)
            ? previousHead : -1;
        if (nextHead < notes.Length && rules.EmptyPress(time - notes[nextHead].StartMs, scratch) &&
            (result < 0 || Math.Abs(notes[nextHead].StartMs - time) < Math.Abs(notes[result].StartMs - time)))
            result = nextHead;
        return result;
    }

    public Note? Apply(Judgement judge, ReadOnlySpan<Note> notes, bool down, BmsChargeGauge? charges)
    {
        double time = judge.TimeMs;
        if (Sustain >= 0)
        {
            if (down)
            {
                pendingRelease = null;
                judge.Analysis?.Holds.Grip(notes[Sustain].Lane);
            }
            else
            {
                ref readonly var note = ref notes[Sustain];
                var grade = rules.ReleaseGrade(head, 0, time, note.EndMs, scratch);
                if (rules.TimedRelease) judge.Timings?.Add(time, note, grade, TimingEdge.Tail, scratch, 0);
                // A successful early LN lift waits for the tail. A new press before
                // the endpoint cancels that lift without hitting the next row.
                if (!rules.ChargeNotes && !rules.NoRelease && time < note.EndMs && grade <= Grade.Good)
                    pendingRelease = grade;
                else End(judge, note, grade, time, charges);
            }
            return null;
        }
        if (!down) return null;
        if (mine < mines.Length && notes[mines[mine]].StartMs == time)
        {
            ResolveMine(judge, notes, time, true);
            return null;
        }
        int index = Target(notes, time);
        if (index < 0)
        {
            int empty = EmptyTarget(notes, time);
            if (empty >= 0) judge.RegisterEmptyPress(notes[empty]);
            return null;
        }
        ref readonly var hit = ref notes[index];
        head = windows.RateAt(time, hit.StartMs);
        Settle(index, notes);
        judge.HeadTiming(hit, head);
        if (hit.IsHold)
        {
            charges?.Begin(hit, time, true);
            Sustain = index;
            if (rules.SplitHold) judge.Record(head, time, hit);
            if (!rules.TimedRelease && time >= hit.EndMs)
                End(judge, hit, rules.SplitHold ? Grade.Perfect : head, time, charges);
        }
        else judge.Record(head, time, hit);
        return hit;
    }

    private void End(Judgement judge, in Note note, Grade grade, double at, BmsChargeGauge? charges)
    {
        Sustain = -1;
        pendingRelease = null;
        if (grade <= Grade.Good) charges?.Grip(note.Lane, at, true, covered: true);
        judge.Record(grade, at, note, tail: true);
    }

    public void Resume(Judgement judge, ReadOnlySpan<Note> notes, bool down)
    {
        if (down) pendingRelease = null;
        else if (!Released) End(judge, notes[Sustain], Grade.Miss, judge.TimeMs, null);
    }

    // A pending mine or a short tail can be due before the oldest skipped head.
    public double Deadline(ReadOnlySpan<Note> notes, bool down)
    {
        due = nextHead;
        double at = nextHead < notes.Length ? Math.BitIncrement(notes[nextHead].StartMs + windows.Late)
            : double.PositiveInfinity;
        if (mine < mines.Length)
        {
            int index = mines[mine];
            double row = down ? notes[index].StartMs : Math.BitIncrement((double)notes[index].StartMs);
            if (row < at) { due = index; at = row; }
        }
        if (Sustain >= 0)
        {
            double end = notes[Sustain].EndMs;
            // JudgeManager expires an unlifted CN on the lane's late BAD cutoff.
            if (rules.TimedRelease) end = Math.BitIncrement(end + windows.Late);
            if (end <= at) { due = Sustain; at = end; }
        }
        return at;
    }

    public void Expire(Judgement judge, ReadOnlySpan<Note> notes, double at, BmsChargeGauge? charges)
    {
        ref readonly var note = ref notes[due];
        if (due == Sustain)
        {
            var grade = rules.TimedRelease ? Grade.Miss : rules.SplitHold ? Grade.Perfect : pendingRelease ?? head;
            End(judge, note, grade, at, charges);
        }
        else if (note.Kind == NoteKind.Mine) ResolveMine(judge, notes, at, judge.IsDown(note.Lane));
        else
        {
            Settle(due, notes);
            if (note.IsHold)
            {
                judge.Analysis?.Holds.Begin(note.Lane);
                charges?.Begin(note, at, judge.IsDown(note.Lane));
            }
            judge.Record(Grade.Miss, at, note);
            if (rules.SplitHold && note.IsHold && !judge.Failed)
                judge.Record(Grade.Miss, at, note, tail: true);
        }
    }

    private void ResolveMine(Judgement judge, ReadOnlySpan<Note> notes, double at, bool hit)
    {
        int index = mines[mine++];
        Settle(index, notes);
        if (hit) judge.Record(Grade.Miss, at, notes[index]);
        else judge.SetAvoided(1, at);
    }
}
