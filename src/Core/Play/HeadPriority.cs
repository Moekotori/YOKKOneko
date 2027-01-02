namespace YokkoNeko.Core.Play;

// Resolve overlapping windows without grading candidates or spending a pill.
internal static class HeadPriority
{
    internal static int Target(ReadOnlySpan<Note> notes, double time, JudgementRules rules,
        O2JamState? o2, bool holding, bool broken)
    {
        if (notes.Length < 2 || time <= notes[0].StartMs) return 0;
        if (rules.Style == JudgeStyle.Ez2Ac) return StartedHead(notes, time);
        // Stable modes keep their original tap order. A press after a broken
        // LN ends can strike the immediate next head instead of re-gripping.
        if (holding)
        {
            if (!broken || time < notes[0].EndMs || o2 == null && !rules.Profile.IndependentHeadLock) return 0;
        }
        else if (!rules.Profile.PreferPerfectHead) return 0;

        for (int i = 0; i < notes.Length; i++)
        {
            ref readonly var note = ref notes[i];
            if (note.Kind != NoteKind.Normal) break;
            if (i != 0 || !holding)
            {
                var best = (o2?.HeadWindows(time, note) ?? rules.Windows).Perfect;
                if (time <= note.StartMs + best.Late)
                    return time >= note.StartMs - best.Early ? i : 0;
                if (note.IsHold || !rules.Profile.PreferPerfectHead) break;
            }
            if (i + 1 < notes.Length && PlayChart.SharesPress(note.StartMs, note.EndMs, notes[i + 1].StartMs))
                break;
        }
        return 0;
    }

    // FNEX keeps an earlier tap until the next row actually starts. A body,
    // shared press or special object must still follow its own lane logic.
    private static int StartedHead(ReadOnlySpan<Note> notes, double time)
    {
        int index = 0;
        while (index + 1 < notes.Length && notes[index].Kind == NoteKind.Normal && !notes[index].IsHold &&
            notes[index + 1].Kind == NoteKind.Normal && notes[index].StartMs < notes[index + 1].StartMs &&
            notes[index + 1].StartMs <= time)
            index++;
        return index;
    }
}
