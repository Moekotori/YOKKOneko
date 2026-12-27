namespace YokkoNeko.Core.Play;

// A judged head and a held key are independent in lazer. A broken hold may
// regain its tail, but does not block the next head from seeing the same key.
internal struct LazerNoteLock
{
    public bool NoGrip;
    public bool MissedNext;
    private bool bodyJudged;

    public bool BreakBody()
    {
        if (bodyJudged) return false;
        bodyJudged = true;
        return true;
    }

    public int Target(ReadOnlySpan<Note> notes, double time, bool holding, JudgementRules rules)
    {
        if (holding) NoGrip = time > notes[0].EndMs + rules.Windows.Late;
        if (MissedNext) return 0;
        int index = 0;
        while (index + 1 < notes.Length && notes[index].Kind == NoteKind.Normal &&
            notes[index + 1].Kind == NoteKind.Normal && notes[index].EndMs < notes[index + 1].StartMs)
        {
            int start = notes[index + 1].StartMs;
            if (time < start && !(index == 0 && holding && rules.TimedRelease &&
                time >= start - rules.EarlyMiss)) break;
            // An early miss consumes the following head but cannot force a miss
            // on the current tail. Both may observe the following release.
            if (index == 0 && holding && !NoGrip && time < start - rules.Windows.Early)
            {
                MissedNext = true;
                return -1;
            }
            index++;
        }
        return index;
    }
}
