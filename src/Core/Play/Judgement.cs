using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public readonly record struct PlayInput(double TimeMs, int Lane, bool Down)
{
    // Zero is a normal edge. A resume stores the whole re-grip mask + 1, including no keys held.
    public int RegripCode { get; init; }
}

public sealed class Judgement
{
    private readonly PlayChart chart;
    private readonly double multiplier;
    public JudgementRules Rules { get; }
    public RoundAnalysis? Analysis { get; init; }
    public ManiaHealthState Health { get; }
    public ManiaAdaptiveSpeedState? Adaptive { get; }
    public bool Failed => Health.Failed != Failure.None;
    public int Total { get; }
    public int Score => (int)Math.Round(Result.Score(Total) * multiplier);

    public Judgement(PlayChart chart, ManiaModSet? mods = null, JudgementProfile? profile = null)
    {
        this.chart = chart;
        mods ??= ManiaModSet.Empty;
        Rules = new(profile ?? JudgementProfile.Default, chart.OverallDifficulty, mods, chart.ChargeNotes);
        Total = chart.Count + (Rules.SplitHold ? chart.NormalHolds : 0);
        cursors = new int[chart.Keys];
        heads = new Grade?[chart.Keys];
        headErrors = new double[chart.Keys];
        expiry = new double[chart.Keys];
        if (chart.HasStacks)
        {
            stacks = new StackedLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) > 0) stacks[i] = new(chart.StackSize(i));
        }
        if (Rules.Family == JudgeFamily.Etterna)
        {
            closest = new EtternaLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) == 0) closest[i] = new(chart.Lane(i));
        }
        multiplier = mods.ScoreMultiplier;
        Health = new(chart, mods, Total - chart.Count);
        if (Rules.ChargeNotes && chart.HoldMode == BmsHoldMode.HellCharge)
            charges = new(chart.Keys);
        if (mods.HasAdaptiveSpeed) Adaptive = new(chart, mods.AdaptiveInitialRate);
    }

    public const int WindowMs = 135;
    public const int RollIntervalMs = 500;
    private readonly int[] cursors;
    private readonly Grade?[] heads;
    private readonly StackedLane?[]? stacks;
    private readonly EtternaLane?[]? closest;
    private readonly BmsChargeGauge? charges;
    private readonly double[] headErrors, expiry;
    private int pressed, broken;
    public Result Result { get; private set; }
    public int TriggeredMines { get; private set; }
    public Grade LastGrade { get; private set; }
    public string LastName { get; private set; } = "";
    public double LastHitMs { get; private set; } = double.NegativeInfinity;
    public double TimeMs { get; private set; } = double.NegativeInfinity;
    public bool IsDown(int lane) => (pressed & (1 << lane)) != 0;
    public bool Holding(int lane) => heads[lane].HasValue || closest?[lane]?.Sustain >= 0;
    public LaneVisibility Visibility(int lane) => closest?[lane]?.Visibility ?? default;
    public bool Hidden(int lane, int index) => Visibility(lane).Hidden(index);
    public bool HeldAhead(int lane, int index) => Visibility(lane).HeldAhead(index);
    public ReadOnlySpan<Note> Remaining(int lane) => chart.Lane(lane)[cursors[lane]..];
    // Indices before this exclusive boundary are covered by the current key.
    public int HeldEndIndex(int lane) => stacks?[lane] is { Active: true } stack
        ? stack.Reached : cursors[lane] + (heads[lane].HasValue || HeldAhead(lane, cursors[lane]) ? 1 : 0);

    // Valid until the next Apply / Advance. This includes the primary head of a stack.
    public ReadOnlySpan<Note> StackHits(int lane) => stacks?[lane] is { } stack
        ? chart.Lane(lane)[stack.NewFrom..stack.Reached] : [];

    // Return only an accepted head. Consumers never infer a hit from key state or a rendered position.
    public Note? Apply(PlayInput input)
    {
        int lane = input.Lane;
        if ((uint)lane >= chart.Keys) throw new ArgumentOutOfRangeException(nameof(input));
        Advance(input.TimeMs);
        if (Failed || input.Down == IsDown(lane)) return null;
        pressed ^= 1 << lane;
        charges?.Grip(lane, TimeMs, input.Down);
        if (closest?[lane] is { } etterna) return ApplyClosest(lane, etterna, input.Down);
        var notes = Remaining(lane);
        if (notes.IsEmpty)
        {
            if (input.Down) EmptyPress(lane);
            return null;
        }
        var next = notes[0];
        if (next.Kind == NoteKind.Mine && input.Down && TimeMs >= next.StartMs)
        {
            // Only mines still in their late window can precede this press. A key
            // already held at a mine's row has been caught by Advance().
            int after = 1;
            while (after < notes.Length && notes[after].Kind == NoteKind.Mine && notes[after].StartMs <= TimeMs)
                after++;
            if (after < notes.Length && notes[after].Kind != NoteKind.Mine &&
                TimeMs >= (notes[after - 1].StartMs + notes[after].StartMs) * .5)
            {
                AvoidMine(lane, after);
                next = notes[after];
            }
        }
        if (next.Kind == NoteKind.Mine)
        {
            if (input.Down && TimeMs >= next.StartMs - Rules.Mine.Early &&
                TimeMs <= next.StartMs + Rules.Mine.Late) Finish(lane, Grade.Miss, TimeMs);
            return null;
        }
        if (Holding(lane))
        {
            if (next.Kind == NoteKind.Roll)
            {
                if (!input.Down) return null;
                expiry[lane] = TimeMs + Rules.RollMs;
                return next;
            }
            if (input.Down)
            {
                // Restoring the same hold does not strike its head a second time.
                expiry[lane] = double.PositiveInfinity;
                return null;
            }
            if (stacks?[lane] is { Active: true } active)
                ReleaseStack(lane, active, false, TimeMs);
            else if (Rules.HoldGraceMs > 0)
                expiry[lane] = TimeMs + Rules.HoldGraceMs;
            else if (Rules.TimedRelease && TimeMs < next.EndMs - ReleaseWindow(lane).Early)
            {
                // A broken hold may still be picked up, with a capped tail.
                broken |= 1 << lane;
                Result = Result with { Combo = 0 };
            }
            else
                Finish(lane, TailGrade(lane, next.EndMs), TimeMs);

            // A lift on the very same row as a timed tail shares the release.
            var remaining = Remaining(lane);
            if (!Failed && Rules.TimedRelease && !remaining.IsEmpty && remaining[0].Kind == NoteKind.Lift &&
                remaining[0].StartMs == next.EndMs) return HitHead(lane, remaining[0]);
            return null;
        }
        if (input.Down == (next.Kind == NoteKind.Lift)) return null;
        return HitHead(lane, next);
    }

    private Note? ApplyClosest(int lane, EtternaLane pending, bool down)
    {
        var notes = chart.Lane(lane);
        if (pending.Sustain >= 0)
        {
            ref readonly var active = ref notes[pending.Sustain];
            if (active.Kind == NoteKind.Roll)
            {
                if (!down) return null;
                pending.Start(pending.Sustain, TimeMs, true, Rules);
                return active;
            }
            pending.Grip(down, TimeMs, Rules);
            return null;
        }
        int index = pending.Closest(notes, TimeMs, down, Rules);
        if (index < 0) return null;
        ref readonly var note = ref notes[index];
        pending.Settle(index);
        bool mine = note.Kind == NoteKind.Mine;
        if (!mine)
        {
            Analysis?.Head(TimeMs - note.StartMs);
            if (note.IsHold && TimeMs < note.EndMs)
                pending.Start(index, TimeMs, note.Kind == NoteKind.Roll, Rules);
        }
        cursors[lane] = pending.FirstVisible;
        Record(mine ? Grade.Miss : Rules.Windows.RateAt(TimeMs, note.StartMs), TimeMs, note.StartMs, mine,
            mineDamage: note.MineDamage);
        return mine ? null : note;
    }

    private Note? HitHead(int lane, in Note next)
    {
        double error = TimeMs - next.StartMs;
        var grade = (chart.Bms.IsScratch(lane) ? Rules.ScratchWindows : Rules.Windows).RateAt(TimeMs, next.StartMs);
        if (grade == Grade.Miss)
        {
            if (TimeMs < next.StartMs && TimeMs >= next.StartMs - Rules.EarlyMiss)
                MissHead(lane, TimeMs);
            else if (next.Kind != NoteKind.Lift) EmptyPress(lane);
            return null;
        }
        Analysis?.Head(error);
        headErrors[lane] = error;
        if (next.IsHold) charges?.Begin(next, TimeMs, true);
        double through = Math.Max(TimeMs, next.StartMs);
        if (stacks?[lane] is { } stack && stack.Begin(chart.Lane(lane), cursors[lane], through))
        {
            heads[lane] = grade;
            CompleteTails(lane, stack, through, TimeMs);
            return next;
        }
        if (next.IsHold && (TimeMs < next.EndMs || Rules.TimedRelease && next.Kind == NoteKind.Normal))
        {
            heads[lane] = grade;
            expiry[lane] = next.Kind == NoteKind.Roll ? TimeMs + Rules.RollMs : double.PositiveInfinity;
            if (Rules.HoldGraceMs > 0 || Rules.SplitHold && next.Kind == NoteKind.Normal)
                Record(grade, TimeMs, next.StartMs);
        }
        else
        {
            if (Rules.SplitHold && next.IsHold && next.Kind == NoteKind.Normal)
                Record(grade, TimeMs, next.StartMs);
            if (!Failed) Finish(lane, grade, TimeMs);
        }
        return next;
    }

    private void EmptyPress(int lane)
    {
        if (Rules.Family != JudgeFamily.Bms) return;
        var notes = chart.Lane(lane);
        int index = cursors[lane];
        // An empty key can belong to the preceding row, even after the last note.
        for (int i = Math.Max(0, index - 1); i <= index && i < notes.Length; i++)
        {
            if (notes[i].Kind != NoteKind.Normal ||
                !Rules.EmptyPress(TimeMs - notes[i].StartMs, chart.Bms.IsScratch(lane))) continue;
            Result = Result with { EmptyPresses = Result.EmptyPresses + 1,
                Combo = Rules.Style == JudgeStyle.Bms5 ? 0 : Result.Combo };
            LastGrade = Grade.Miss;
            LastName = "MISS";
            LastHitMs = TimeMs;
            break;
        }
    }

    private void MissHead(int lane, double at)
    {
        ref readonly var note = ref Remaining(lane)[0];
        if (Rules.SplitHold && note.IsHold && note.Kind == NoteKind.Normal)
        {
            heads[lane] = Grade.Miss;
            charges?.Begin(note, at, IsDown(lane));
            broken |= 1 << lane;
            Record(Grade.Miss, at, note.StartMs);
        }
        else Finish(lane, Grade.Miss, at);
    }

    private HitWindows ReleaseWindow(int lane) => chart.Bms.IsScratch(lane) ? Rules.ScratchRelease : Rules.Release;

    private Grade TailGrade(int lane, int end)
    {
        var tail = Rules.ReleaseGrade(heads[lane]!.Value, headErrors[lane], TimeMs, end, chart.Bms.IsScratch(lane));
        if ((broken & (1 << lane)) == 0) return tail;
        return Rules.ChargeNotes ? Grade.Miss : tail < Grade.Meh ? Grade.Meh : tail;
    }

    private void CompleteTails(int lane, StackedLane stack, double through, double at)
    {
        var notes = chart.Lane(lane);
        while (!Failed && stack.Active && stack.NextEnd <= through && !(Rules.TimedRelease && stack.AtLastHold))
        {
            ref readonly var note = ref notes[stack.Pop()];
            RecordStack(lane, note, heads[lane]!.Value, at);
        }
        if (stack.Active && Rules.TimedRelease && stack.AtLastHold)
            through = Math.Min(through, Math.BitDecrement((double)stack.NextEnd));
        while (cursors[lane] < stack.Reached && notes[cursors[lane]].EndMs <= through)
            cursors[lane]++;
        if (!stack.Active) heads[lane] = null;
    }

    private void RecordStack(int lane, in Note note, Grade grade, double at)
    {
        // Overlapping objects share the physical press and only the last tail can
        // demand a release. Settle each split LN's two results in tail order.
        if (Rules.SplitHold && note.IsHold)
            Record(heads[lane]!.Value, at, note.StartMs);
        if (!Failed) Record(grade, at, note.EndMs, error: headErrors[lane]);
    }

    private void ReleaseStack(int lane, StackedLane stack, bool lost, double at)
    {
        var notes = chart.Lane(lane);
        // An early release can only settle heads that the press already covered.
        // Later heads remain playable, including after an interrupted re-grip.
        while (!Failed && stack.Active)
        {
            ref readonly var note = ref notes[stack.Pop()];
            var grade = Rules.HoldGraceMs > 0 ?
                (at + Rules.HoldGraceMs >= note.EndMs ? heads[lane]!.Value : Grade.Miss) :
                TailGrade(lane, note.EndMs);
            RecordStack(lane, note, lost ? Grade.Miss : grade, at);
        }
        cursors[lane] = stack.Reached;
        heads[lane] = null;
    }

    // Re-grip held notes during the resume countdown. Other keys must be lifted before a new hit.
    public void Resume(int downMask)
    {
        pressed = downMask;
        if (charges != null)
            for (int i = 0; i < chart.Keys; i++) charges.Grip(i, TimeMs, IsDown(i));
        for (int i = 0; i < chart.Keys; i++)
            if (closest?[i] is { Sustain: >= 0 } active)
            {
                if (chart.Lane(i)[active.Sustain].Kind != NoteKind.Roll) active.Grip(IsDown(i), TimeMs, Rules);
            }
            else if (!Failed && Holding(i) && Remaining(i)[0].Kind != NoteKind.Roll)
            {
                if (IsDown(i)) expiry[i] = double.PositiveInfinity;
                else if (stacks?[i] is { Active: true } stack) ReleaseStack(i, stack, true, TimeMs);
                else if (Rules.HoldGraceMs > 0) expiry[i] = Math.Min(expiry[i], TimeMs + Rules.HoldGraceMs);
                else Finish(i, Grade.Miss, TimeMs);
            }
    }

    // Resolve in deadline order across columns even after a long frame. Heads include the late
    // boundary. A timed tail accepts releases through its own inclusive late window.
    public void Advance(double timeMs)
    {
        if (!double.IsFinite(timeMs) || timeMs < TimeMs) throw new ArgumentOutOfRangeException(nameof(timeMs));
        TimeMs = timeMs;
        if (stacks != null)
            for (int i = 0; i < stacks.Length; i++) stacks[i]?.Cover(chart.Lane(i), timeMs);
        while (!Failed)
        {
            int first = -1;
            double deadline = double.PositiveInfinity;
            for (int i = 0; i < chart.Keys; i++)
            {
                var notes = Remaining(i);
                if (notes.IsEmpty) continue;
                ref readonly var note = ref notes[0];
                double due = closest?[i] is { } pending
                    ? pending.Deadline(chart.Lane(i), IsDown(i), Rules) : note.Kind switch
                {
                    NoteKind.Mine => IsDown(i) ? note.StartMs : Math.BitIncrement(note.StartMs + Rules.Mine.Late),
                    _ when stacks?[i] is { Active: true } stack => Rules.TimedRelease && stack.AtLastHold
                        ? Math.BitIncrement(stack.NextEnd + ReleaseWindow(i).Late) : stack.NextEnd,
                    _ when !Holding(i) => Math.BitIncrement(note.StartMs +
                        (chart.Bms.IsScratch(i) ? Rules.ScratchTimeout : Rules.LateTimeout)),
                    _ when note.Kind == NoteKind.Roll || Rules.HoldGraceMs > 0 =>
                        Math.Min(note.EndMs, Math.BitIncrement(expiry[i])),
                    _ when Rules.TimedRelease => Math.BitIncrement(note.EndMs + ReleaseWindow(i).Late),
                    _ => note.EndMs
                };
                if (due <= timeMs && due < deadline)
                {
                    deadline = due;
                    first = i;
                }
            }
            charges?.Advance(Math.Min(timeMs, deadline), Health);
            if (first < 0 || Failed) break;
            if (closest?[first] is { } etterna)
            {
                int index = etterna.DueIndex;
                ref readonly var due = ref chart.Lane(first)[index];
                if (index == etterna.Sustain)
                {
                    if (deadline < due.EndMs) DropHold(deadline);
                    etterna.End();
                }
                else
                {
                    etterna.Settle(index);
                    if (due.Kind == NoteKind.Mine && !IsDown(first))
                        Result = Result with { AvoidedMines = Result.AvoidedMines + 1 };
                    else Record(Grade.Miss, deadline, due.StartMs, due.Kind == NoteKind.Mine, mineDamage: due.MineDamage);
                }
                cursors[first] = etterna.FirstVisible;
                continue;
            }
            if (stacks?[first] is { Active: true } active)
            {
                if (Rules.TimedRelease && active.AtLastHold) ReleaseStack(first, active, true, deadline);
                else CompleteTails(first, active, deadline, deadline);
                continue;
            }
            ref readonly var next = ref Remaining(first)[0];
            if (next.Kind == NoteKind.Mine && !IsDown(first))
            {
                // Avoidance advances the lane without granting free combo, health or accuracy.
                AvoidMine(first);
                continue;
            }
            if (!Holding(first))
            {
                MissHead(first, deadline);
                continue;
            }
            bool dropped = next.Kind == NoteKind.Roll ? deadline < next.EndMs :
                Rules.TimedRelease || deadline < next.EndMs;
            var grade = dropped ? Grade.Miss : Rules.SplitHold && next.Kind == NoteKind.Normal
                ? ((broken & (1 << first)) != 0 ? Grade.Miss : Grade.Perfect) : heads[first]!.Value;
            Finish(first, grade, deadline);
        }
        Adaptive?.Advance(timeMs);
    }

    private void AvoidMine(int lane, int count = 1)
    {
        cursors[lane] += count;
        Result = Result with { AvoidedMines = Result.AvoidedMines + count };
    }

    private void Finish(int lane, Grade grade, double at)
    {
        ref readonly var note = ref Remaining(lane)[0];
        if (note.IsHold && grade <= Grade.Good) charges?.Grip(lane, at, true, covered: true);
        if (Holding(lane) && Rules.HoldGraceMs > 0)
        {
            // Etterna scored the head on press. Only a failed sustain changes the result.
            if (grade == Grade.Miss) DropHold(at);
        }
        else Record(grade, at, Holding(lane) ? note.EndMs : note.StartMs, note.Kind == NoteKind.Mine,
            mineDamage: note.MineDamage);
        cursors[lane]++;
        heads[lane] = null;
        broken &= ~(1 << lane);
    }

    private void DropHold(double at)
    {
        Result = Result.DropHold();
        Analysis?.Point(at, Result.Accuracy);
        Health.Apply(Grade.Miss, Result);
        LastGrade = Grade.Miss;
        LastName = "DROP";
        LastHitMs = at;
    }

    private void Record(Grade grade, double at, int objectTime, bool hitMine = false, double? error = null,
        byte mineDamage = 0)
    {
        Adaptive?.Apply(objectTime, at, grade);
        Result = Result.Add(grade, Rules, error ?? at - objectTime, hitMine);
        Analysis?.Point(at, Result.Accuracy);
        if (hitMine) TriggeredMines++;
        Health.Apply(grade, Result, hitMine, mineDamage);
        LastGrade = grade;
        LastName = hitMine && Rules.Style == JudgeStyle.Etterna ? "MINE" : Rules.GradeName(grade);
        LastHitMs = at;
    }
}
