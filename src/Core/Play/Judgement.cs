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
    private readonly RoundAnalysis? analysis;
    public RoundAnalysis? Analysis
    {
        get => analysis;
        init
        {
            value?.Bind(chart);
            analysis = value;
        }
    }
    public HitTimings? Timings { get; init; }
    public MissMap? Misses { get; init; }
    public double MaximumAccuracy => Health.MaximumAccuracy(Result);
    // Only an offline replay attaches this sink. Use the actual settlement time,
    // including deadlines crossed between two edges and a mine avoided at expiry.
    public Action<double, int>? ScoreChanged { get; init; }
    // Report the judgement deadline even when one update crosses several rows.
    public Action<double>? MistakeAt { get; init; }
    // A normal LN scores at its end. Its physical press still has its own timing mark.
    public Action<int, Grade, double>? NoteJudged { get; init; }
    // Offline observers need the original object and the exact sustain deadline.
    public Action<Note, double>? HoldDropped { get; init; }
    public Action<Note>? MineTriggered { get; init; }
    // Sound of a non-consuming MISS, valid only for this input.
    public HitSample? EmptySample { get; private set; }
    public O2JamState? O2 { get; }
    public ManiaHealthState Health { get; }
    public ManiaAdaptiveSpeedState? Adaptive { get; }
    // When watching a recorded run, keep the local gauge result for analysis.
    // A client with different life drain may have recorded many more inputs.
    public bool ContinueAfterFailure { get; init; }
    public bool Failed => !ContinueAfterFailure && Health.Failed != Failure.None;
    public int Total { get; }
    public int Score => (int)Math.Round(Result.Score(Total) * multiplier);

    public Judgement(PlayChart chart, ManiaModSet? mods = null, JudgementProfile? profile = null,
        StableFrameClock frames = default, double? bmsGauge = null)
    {
        chart = chart.ForJudgement(profile);
        this.chart = chart;
        mods ??= ManiaModSet.Empty;
        Rules = new(profile ?? JudgementProfile.Default, chart.OverallDifficulty, mods, chart.ChargeNotes);
        if (Rules.Family == JudgeFamily.O2Jam) O2 = new(chart, Rules);
        Total = chart.Count + (Rules.ScoresSustains ? chart.Sustains : Rules.SplitHold ? chart.NormalHolds : 0);
        cursors = new int[chart.Keys];
        heads = new Grade?[chart.Keys];
        brokenAt = new double?[chart.Keys];
        headErrors = new double[chart.Keys];
        expiry = new double[chart.Keys];
        if (Rules.Style == JudgeStyle.OsuLazer) lazer = new LazerNoteLock[chart.Keys];
        if (Rules.StableHolds && chart.HasLongNotes) stable = new(chart.Keys, frames);
        if (Rules.Style == JudgeStyle.Ez2Ac && (chart.HasLongNotes || chart.HasStacks))
        {
            ez2Ac = new Ez2AcLane[chart.Keys];
            for (int i = 0; i < chart.Keys; i++) ez2Ac[i] = new(chart.Lane(i), Rules.EarlyMiss);
        }
        else if (chart.HasStacks)
        {
            stacks = new StackedLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) > 0) stacks[i] = new(chart.StackSize(i));
        }
        if (Rules.UsesClosestRow)
        {
            closest = new EtternaLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) == 0) closest[i] = new(chart.Lane(i));
        }
        if (Rules.Family == JudgeFamily.Bms)
        {
            beatoraja = new BeatorajaLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) == 0 && BeatorajaLane.Supports(chart.Lane(i)))
                    beatoraja[i] = new(chart.Lane(i), Rules, chart.Bms.IsScratch(i));
        }
        multiplier = mods.ScoreMultiplier;
        Health = new(chart, mods, Total - chart.Count, Rules.Family, bmsGauge);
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
    private readonly BeatorajaLane?[]? beatoraja;
    private readonly Ez2AcLane[]? ez2Ac;
    private readonly BmsChargeGauge? charges;
    private readonly double[] headErrors, expiry;
    private readonly LazerNoteLock[]? lazer;
    private readonly StableHolds? stable;
    private int pressed;
    // The first break belongs to the pending tail, even across a re-grip.
    private readonly double?[] brokenAt;
    public double? HoldBreakMs(int lane) => brokenAt[lane];
    public bool MissedHoldHead(int lane) => heads[lane] == Grade.Miss;
    public Result Result { get; private set; }
    public int TriggeredMines { get; private set; }
    public Grade LastGrade { get; private set; }
    public string LastName { get; private set; } = "";
    public int FurthestHeadMs { get; private set; } = int.MinValue;
    public double LastHitMs { get; private set; } = double.NegativeInfinity;
    public double TimeMs { get; private set; } = double.NegativeInfinity;
    public bool IsDown(int lane) => (pressed & (1 << lane)) != 0;
    public bool Holding(int lane) => heads[lane].HasValue || closest?[lane]?.Sustain >= 0 ||
        ez2Ac?[lane] is { Holding: true } || beatoraja?[lane]?.Sustain >= 0;
    public bool Rolling(int lane) => closest?[lane] is { Sustain: >= 0 } active
        ? chart.Lane(lane)[active.Sustain].Kind == NoteKind.Roll
        : heads[lane].HasValue && Remaining(lane)[0].Kind == NoteKind.Roll;
    // A roll needs fresh taps, not a held key. Closest-note rules may sustain
    // a different object from the first still-visible note in this lane.
    public bool NeedsRegrip(int lane) => ez2Ac?[lane] is { Active: true } ||
        beatoraja?[lane] is { Sustain: >= 0, Released: false } ||
        (closest?[lane]?.Sustain >= 0 || heads[lane].HasValue) && !Rolling(lane);
    // A pending tail can survive a dropped key. A roll stays active between taps.
    public bool Sustaining(int lane) => Holding(lane) &&
        (!NeedsRegrip(lane) || IsDown(lane) && (lazer == null || !lazer[lane].NoGrip));
    public LaneVisibility Visibility(int lane) => closest?[lane]?.Visibility ?? beatoraja?[lane]?.Visibility ??
        ez2Ac?[lane].Visibility ?? default;
    public bool Hidden(int lane, int index) => Visibility(lane).Hidden(index);
    public bool HeldAhead(int lane, int index) => Visibility(lane).HeldAhead(index);
    public ReadOnlySpan<Note> Remaining(int lane) => chart.Lane(lane)[cursors[lane]..];
    // Indices before this exclusive boundary are covered by the current key.
    public int HeldEndIndex(int lane) => ez2Ac?[lane] is { Holding: true } body
        ? body.HeldEnd : stacks?[lane] is { Active: true } stack
        ? stack.Reached : cursors[lane] + (heads[lane].HasValue || HeldAhead(lane, cursors[lane]) ? 1 : 0);

    // Valid until the next Apply / Advance. This includes the primary head of a stack.
    public ReadOnlySpan<Note> StackHits(int lane) => ez2Ac?[lane] is { } body
        ? chart.Lane(lane)[body.NewFrom..body.Reached] : stacks?[lane] is { } stack
        ? chart.Lane(lane)[stack.NewFrom..stack.Reached] : [];

    // Return only an accepted head. Consumers never infer a hit from key state or a rendered position.
    public Note? Apply(PlayInput input)
    {
        EmptySample = null;
        int lane = input.Lane;
        if ((uint)lane >= chart.Keys) throw new ArgumentOutOfRangeException(nameof(input), "issue.judge.lane");
        Advance(input.TimeMs);
        if (Failed || input.Down == IsDown(lane)) return null;
        if (!input.Down && Analysis != null && NeedsRegrip(lane) && (lazer == null || !lazer[lane].NoGrip))
        {
            int end = ez2Ac?[lane] is { Active: true } fnex ? fnex.LastEnd :
                beatoraja?[lane] is { Sustain: >= 0 } ln ? chart.Lane(lane)[ln.Sustain].EndMs :
                closest?[lane] is { Sustain: >= 0 } activeHold ? chart.Lane(lane)[activeHold.Sustain].EndMs :
                stacks?[lane] is { Active: true } stack ? stack.LastEnd : Remaining(lane)[0].EndMs;
            double allowance = ez2Ac != null ? 0 : Rules.HoldGraceMs > 0 ? Rules.HoldGraceMs :
                lazer != null ? Rules.EarlyReleaseMiss : ReleaseWindow(lane).Early;
            Analysis.Holds.Lift(lane, TimeMs - end, allowance, Rules.HoldGraceMs > 0 && stacks?[lane] is not { Active: true });
        }
        pressed ^= 1 << lane;
        charges?.Grip(lane, TimeMs, input.Down);
        if (ez2Ac?[lane] is { Active: true } body)
        {
            if (input.Down) Analysis?.Holds.Grip(lane);
            body.Grip(input.Down, TimeMs);
            var column = chart.Lane(lane);
            if (input.Down && body.Reached < column.Length && column[body.Reached].Kind == NoteKind.Normal)
                return HitHead(lane, column[body.Reached]);
            return null;
        }
        if (closest?[lane] is { } etterna) return ApplyClosest(lane, etterna, input.Down);
        if (beatoraja?[lane] is { } bms)
        {
            var hit = bms.Apply(this, chart.Lane(lane), input.Down, charges);
            cursors[lane] = bms.FirstVisible;
            return hit;
        }
        var notes = Remaining(lane);
        if (notes.IsEmpty)
        {
            if (input.Down) EmptyPress(lane);
            return null;
        }
        var next = notes[0];
        // Both stable modes lock a column until the start of a note that was hit early.
        if (input.Down && Rules.LockUntilStart && cursors[lane] > 0 &&
            TimeMs < chart.Lane(lane)[cursors[lane] - 1].StartMs) return null;
        if (input.Down && lazer != null && stacks?[lane] is not { Active: true })
        {
            int target = lazer[lane].Target(notes, TimeMs, Holding(lane), Rules);
            if (target < 0)
            {
                Analysis?.Holds.Grip(lane);
                HeadTiming(notes[1], Grade.Miss);
                Record(Grade.Miss, TimeMs, notes[1]);
                return null;
            }
            if (target > 0) return HitLater(lane, notes, target);
        }
        if (input.Down && (Rules.Profile.PreferPerfectHead || Rules.Profile.IndependentHeadLock) &&
            stacks?[lane] is not { Active: true })
        {
            int target = HeadPriority.Target(notes, TimeMs, Rules, O2, Holding(lane), brokenAt[lane].HasValue);
            if (target > 0)
            {
                // Settle missed objects first so the new strike starts the next combo.
                for (int i = 0; i < target && !Failed; i++) Finish(lane, Grade.Miss, TimeMs);
                return Failed ? null : HitHead(lane, notes[target]);
            }
        }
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
                AvoidMine(lane, TimeMs, after);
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
                if (lazer == null || !lazer[lane].NoGrip) Analysis?.Holds.Grip(lane);
                expiry[lane] = double.PositiveInfinity;
                if (stable != null && stacks?[lane] is not { Active: true })
                {
                    headErrors[lane] = TimeMs - next.StartMs;
                    stable.Start(lane, next, TimeMs);
                }
                return null;
            }
            if (lazer != null && lazer[lane].NoGrip) return null;
            if (stacks?[lane] is { Active: true } active)
                ReleaseStack(lane, active, false, TimeMs);
            else if (Rules.HoldGraceMs > 0)
                expiry[lane] = TimeMs + Rules.HoldGraceMs;
            else
                Release(lane, next.EndMs);

            // A lift on the very same row as a timed tail shares the release.
            var remaining = Remaining(lane);
            if (!Failed && Rules.TimedRelease && !remaining.IsEmpty && remaining[0].Kind == NoteKind.Lift &&
                remaining[0].StartMs == next.EndMs) return HitHead(lane, remaining[0]);
            return null;
        }
        if (input.Down == (next.Kind == NoteKind.Lift)) return null;
        return HitHead(lane, next);
    }

    private Note? HitLater(int lane, ReadOnlySpan<Note> notes, int target)
    {
        // A successful hit forces preceding unfinished objects to miss. Combo
        // observes the new hit first, then the forced misses, all at this time.
        bool held = Holding(lane);
        cursors[lane] += target;
        heads[lane] = null;
        brokenAt[lane] = null;
        lazer![lane] = default;
        var hit = HitHead(lane, notes[target]);
        for (int i = 0; i < target && !Failed; i++)
        {
            if (i != 0 || !held) Record(Grade.Miss, TimeMs, notes[i]);
            if (!Failed && Rules.SplitHold && notes[i].IsHold)
                Record(Grade.Miss, TimeMs, notes[i], tail: true);
        }
        return hit;
    }

    private void Release(int lane, int end)
    {
        stable?.Stop(lane);
        double miss = lazer == null ? ReleaseWindow(lane).Early : Rules.EarlyReleaseMiss;
        if (Rules.TimedRelease && TimeMs < end - miss)
        {
            if (O2 != null)
            {
                if (brokenAt[lane].HasValue) return;
                O2.BreakStreak();
            }
            brokenAt[lane] ??= TimeMs;
            if (lazer == null || lazer[lane].BreakBody()) Result = Result with { Combo = 0 };
            return;
        }
        var grade = TailGrade(lane, end);
        if (Rules.TimedRelease)
            Timings?.Add(TimeMs, Remaining(lane)[0], grade, TimingEdge.Tail, chart.Bms.IsScratch(lane),
                O2?.Tail(lane).Good ?? default, Rules.Profile.O2JamGrid ? Remaining(lane)[0].SourceEndMs : null);
        Finish(lane, grade, TimeMs);
        // A second head may already have received an early miss during re-grip.
        if (lazer != null && !Failed && Holding(lane)) Release(lane, Remaining(lane)[0].EndMs);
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
            if (down) Analysis?.Holds.Grip(lane);
            pending.Grip(down, TimeMs, Rules);
            return null;
        }
        int index = pending.Closest(notes, TimeMs, down, Rules);
        if (index < 0) return null;
        ref readonly var note = ref notes[index];
        pending.Settle(index);
        if (down && Rules.Mine.Late > 0)
        {
            int avoided = pending.AvoidPassedMines(notes, TimeMs);
            if (avoided > 0) SetAvoided(avoided, TimeMs);
        }
        bool mine = note.Kind == NoteKind.Mine;
        var grade = mine ? Grade.Miss : Rules.Windows.RateAt(TimeMs, note.StartMs);
        if (!mine)
        {
            HeadTiming(note, grade);
            if (note.IsHold && TimeMs < note.EndMs)
                pending.Start(index, TimeMs, note.Kind == NoteKind.Roll, Rules);
        }
        cursors[lane] = pending.FirstVisible;
        Record(grade, TimeMs, note);
        return mine ? null : note;
    }

    internal void HeadTiming(in Note note, Grade grade)
    {
        // An early press in the miss band is feedback, not a calibration sample.
        if (note.IsHold) Analysis?.Holds.Begin(note.Lane);
        double? source = Rules.Profile.O2JamGrid ? note.SourceStartMs : null;
        if (grade != Grade.Miss) Analysis?.Head(note, TimeMs - (source ?? note.StartMs));
        Timings?.Add(TimeMs, note, grade, note.Kind == NoteKind.Lift ? TimingEdge.Lift : TimingEdge.Press,
            chart.Bms.IsScratch(note.Lane), O2?.HeadWindow ?? default, source);
    }

    private Note? HitHead(int lane, in Note next)
    {
        double error = TimeMs - next.StartMs;
        var grade = O2?.Press(lane, TimeMs, next) ??
            (chart.Bms.IsScratch(lane) ? Rules.ScratchWindows : Rules.Windows).RateAt(TimeMs, next.StartMs);
        bool stableHold = stable != null && next.IsHold && next.Kind == NoteKind.Normal;
        if (stableHold && grade == Grade.Miss && error >= -Rules.EarlyMiss) grade = Grade.Meh;
        if (grade == Grade.Miss)
        {
            if (O2 != null) return null;
            if (TimeMs < next.StartMs && TimeMs >= next.StartMs - Rules.EarlyMiss)
                MissHead(lane, TimeMs, byPress: true);
            else if (next.Kind != NoteKind.Lift) EmptyPress(lane);
            return null;
        }
        if (ez2Ac?[lane] is { } body && next.Kind == NoteKind.Normal)
        {
            HeadTiming(next, Ez2AcLane.HeadGrade(next, grade));
            body.Begin(cursors[lane], grade, true, TimeMs);
            CoverEz2Ac(lane, body, TimeMs);
            return next;
        }
        HeadTiming(next, grade);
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
            if (stableHold) stable!.Start(lane, next, TimeMs);
            expiry[lane] = next.Kind == NoteKind.Roll ? TimeMs + Rules.RollMs : double.PositiveInfinity;
            if (Rules.HoldGraceMs > 0 || Rules.SplitHold && next.Kind == NoteKind.Normal)
                Record(grade, TimeMs, next);
        }
        else
        {
            if (Rules.SplitHold && next.IsHold && next.Kind == NoteKind.Normal)
                Record(grade, TimeMs, next);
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
            RegisterEmptyPress(notes[i]);
            break;
        }
    }

    internal void RegisterEmptyPress(in Note target)
    {
        EmptySample = target.Sample;
        Result = Result with { EmptyPresses = Result.EmptyPresses + 1,
            Combo = Rules.Style == JudgeStyle.Bms5 ? 0 : Result.Combo };
        Health.EmptyPress();
        LastGrade = Grade.Miss;
        LastName = "MISS";
        LastHitMs = TimeMs;
        MistakeAt?.Invoke(TimeMs);
    }

    private void MissHead(int lane, double at, bool byPress = false)
    {
        int index = ez2Ac?[lane] is { Active: true } active ? active.Reached : cursors[lane];
        ref readonly var note = ref chart.Lane(lane)[index];
        O2?.Missed(lane, note);
        if (note.IsHold) Analysis?.Holds.Begin(lane);
        if (byPress) HeadTiming(note, Grade.Miss);
        if (ez2Ac?[lane] is { } body && note.Kind == NoteKind.Normal)
        {
            body.Begin(cursors[lane], Grade.Miss, !byPress && IsDown(lane), at);
            CoverEz2Ac(lane, body, at);
        }
        else if (Rules.SplitHold && note.IsHold && note.Kind == NoteKind.Normal)
        {
            heads[lane] = Grade.Miss;
            // A timed-out head does not acquire a key already down from an earlier note.
            if (lazer != null && Rules.TimedRelease) lazer[lane].NoGrip = !byPress;
            charges?.Begin(note, at, IsDown(lane));
            brokenAt[lane] = at;
            Record(Grade.Miss, at, note);
        }
        else Finish(lane, Grade.Miss, at);
    }

    private void CoverEz2Ac(int lane, Ez2AcLane body, double at)
    {
        var notes = chart.Lane(lane);
        int start = notes[body.Reached].StartMs;
        do
        {
            ref readonly var note = ref notes[body.Reached];
            Record(body.Cover(note, chart.Timing, at), at, note);
        }
        while (!Failed && body.Reached < notes.Length && notes[body.Reached].StartMs == start);
        cursors[lane] = body.FirstVisible;
    }

    private HitWindows ReleaseWindow(int lane) => O2?.Tail(lane) ??
        (chart.Bms.IsScratch(lane) ? Rules.ScratchRelease : Rules.Release);

    private Grade TailGrade(int lane, int end, bool physical = true)
    {
        if (O2 != null)
        {
            if (brokenAt[lane].HasValue) return Grade.Miss;
            var release = O2.Tail(lane).RateAt(TimeMs, end);
            if (release == Grade.Miss) return Grade.Miss;
            if (Rules.NoRelease) return Rules.SplitHold ? Grade.Perfect : heads[lane]!.Value;
            return physical ? O2.Assist(release) : release;
        }
        if (stable != null && stacks?[lane] is not { Active: true })
            return StableHolds.GradeAt(Remaining(lane)[0], Rules, headErrors[lane], TimeMs - end,
                brokenAt[lane].HasValue);
        var tail = Rules.ReleaseGrade(heads[lane]!.Value, headErrors[lane], TimeMs, end, chart.Bms.IsScratch(lane));
        if (!brokenAt[lane].HasValue) return tail;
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
            Record(heads[lane]!.Value, at, note);
        if (!Failed) Record(grade, at, note, tail: note.IsHold, error: headErrors[lane]);
    }

    private void ReleaseStack(int lane, StackedLane stack, bool lost, double at)
    {
        var notes = chart.Lane(lane);
        // An early release can only settle heads that the press already covered.
        // Later heads remain playable, including after an interrupted re-grip.
        bool timed = !lost && Rules.TimedRelease;
        while (!Failed && stack.Active)
        {
            ref readonly var note = ref notes[stack.Pop()];
            var grade = Rules.HoldGraceMs > 0 ?
                (at + Rules.HoldGraceMs >= note.EndMs ? heads[lane]!.Value : Grade.Miss) :
                TailGrade(lane, note.EndMs, timed && !stack.Active);
            if (timed && !stack.Active)
                Timings?.Add(at, note, grade, TimingEdge.Tail, chart.Bms.IsScratch(lane),
                    O2?.Tail(lane).Good ?? default, Rules.Profile.O2JamGrid ? note.SourceEndMs : null);
            RecordStack(lane, note, lost ? Grade.Miss : grade, at);
        }
        cursors[lane] = stack.Reached;
        heads[lane] = null;
    }

    // Re-grip held notes during the resume countdown. Other keys must be lifted before a new hit.
    public void Resume(int downMask)
    {
        int prior = pressed;
        pressed = downMask;
        if (charges != null)
            for (int i = 0; i < chart.Keys; i++) charges.Grip(i, TimeMs, IsDown(i));
        for (int i = 0; i < chart.Keys; i++)
            if (ez2Ac?[i] is { Active: true } body)
            {
                // An unchanged resume mask is not a new edge at a pending pulse.
                if (body.Holding != IsDown(i)) body.Grip(IsDown(i), TimeMs);
            }
            else if (closest?[i] is { Sustain: >= 0 } active)
            {
                if (NeedsRegrip(i)) active.Grip(IsDown(i), TimeMs, Rules);
            }
            else if (beatoraja?[i] is { Sustain: >= 0 } bms)
            {
                if (!Failed) bms.Resume(this, chart.Lane(i), IsDown(i));
                cursors[i] = bms.FirstVisible;
            }
            else if (!Failed && NeedsRegrip(i))
            {
                if (IsDown(i))
                {
                    if (lazer != null) lazer[i].NoGrip = false;
                    if (stable != null && stacks?[i] is not { Active: true } && (prior & (1 << i)) == 0)
                        stable.Start(i, Remaining(i)[0], TimeMs);
                    expiry[i] = double.PositiveInfinity;
                }
                else if (stacks?[i] is { Active: true } stack) ReleaseStack(i, stack, true, TimeMs);
                else if (Rules.HoldGraceMs > 0) expiry[i] = Math.Min(expiry[i], TimeMs + Rules.HoldGraceMs);
                else Finish(i, Grade.Miss, TimeMs);
            }
    }

    // Resolve in deadline order across columns even after a long frame. Heads include the late
    // boundary. A timed tail accepts releases through its own inclusive late window.
    public void Advance(double timeMs)
    {
        if (!double.IsFinite(timeMs) || timeMs < TimeMs) throw new ArgumentOutOfRangeException(nameof(timeMs), "issue.judge.time");
        TimeMs = timeMs;
        if (ez2Ac != null)
            foreach (var body in ez2Ac) body.ClearHits();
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
                    _ when beatoraja?[i] is { } bms => bms.Deadline(chart.Lane(i), IsDown(i)),
                    _ when ez2Ac?[i] is { Active: true } body => body.Deadline(chart.Lane(i), Rules.LateTimeout),
                    NoteKind.Mine => IsDown(i) ? note.StartMs : Math.BitIncrement(note.StartMs + Rules.Mine.Late),
                    _ when stacks?[i] is { Active: true } stack => Rules.TimedRelease && stack.AtLastHold
                        ? Math.BitIncrement(stack.NextEnd + ReleaseWindow(i).Late) : stack.NextEnd,
                    NoteKind.Normal when stable != null && note.IsHold =>
                        StableHolds.Deadline(note, Rules, Holding(i), IsDown(i)),
                    _ when O2 != null && !Holding(i) => O2.Deadline(i, note),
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
            charges?.Advance(Math.Min(timeMs, deadline), Health, Analysis?.Timeline, Result.Accuracy);
            if (stable != null) Result = Result.AddTicks(stable.Advance(Math.Min(timeMs, deadline)));
            if (ez2Ac != null)
            {
                int ticks = 0;
                double through = Math.Min(timeMs, deadline);
                foreach (var column in ez2Ac) ticks += column.Advance(through);
                if (ticks != 0) Result = Result.AddTicks(ticks);
            }
            if (first < 0 || Failed) break;
            if (beatoraja?[first] is { } bmsLane)
            {
                bmsLane.Expire(this, chart.Lane(first), deadline, charges);
                cursors[first] = bmsLane.FirstVisible;
                continue;
            }
            if (ez2Ac?[first] is { Active: true } fnex)
            {
                if (fnex.Expire(deadline)) cursors[first] = fnex.FirstVisible;
                else CoverEz2Ac(first, fnex, deadline);
                continue;
            }
            if (closest?[first] is { } etterna)
            {
                int index = etterna.DueIndex;
                ref readonly var due = ref chart.Lane(first)[index];
                if (index == etterna.Sustain)
                {
                    FinishSustain(due, deadline, deadline >= due.EndMs);
                    etterna.End();
                }
                else
                {
                    etterna.Settle(index);
                    if (due.Kind == NoteKind.Mine && !IsDown(first))
                        SetAvoided(1, deadline);
                    else Record(Grade.Miss, deadline, due);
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
                AvoidMine(first, deadline);
                continue;
            }
            if (!Holding(first))
            {
                MissHead(first, deadline);
                continue;
            }
            if (stable != null && next.Kind == NoteKind.Normal)
            {
                var overheld = IsDown(first) ? StableHolds.GradeAt(next, Rules, headErrors[first],
                    stable.OverholdError(next.EndMs, Rules), brokenAt[first].HasValue) : Grade.Miss;
                Finish(first, overheld, deadline);
                continue;
            }
            bool dropped = next.Kind == NoteKind.Roll ? deadline < next.EndMs :
                Rules.TimedRelease || deadline < next.EndMs;
            var grade = dropped ? Grade.Miss : Rules.SplitHold && next.Kind == NoteKind.Normal
                ? (brokenAt[first].HasValue ? Grade.Miss : Grade.Perfect) : heads[first]!.Value;
            Finish(first, grade, deadline);
        }
        Adaptive?.Advance(timeMs);
    }

    private void AvoidMine(int lane, double at, int count = 1)
    {
        cursors[lane] += count;
        SetAvoided(count, at);
    }

    internal void SetAvoided(int count, double at)
    {
        Result = Result with { AvoidedMines = Result.AvoidedMines + count };
        ScoreChanged?.Invoke(at, Score);
    }

    private void Finish(int lane, Grade grade, double at)
    {
        stable?.Stop(lane);
        ref readonly var note = ref Remaining(lane)[0];
        if (note.IsHold && grade <= Grade.Good) charges?.Grip(lane, at, true, covered: true);
        if (Holding(lane) && Rules.HoldGraceMs > 0)
        {
            FinishSustain(note, at, grade != Grade.Miss);
        }
        else Record(grade, at, note, tail: Holding(lane));
        cursors[lane]++;
        heads[lane] = null;
        brokenAt[lane] = null;
        if (lazer == null) return;
        bool consumed = lazer[lane].MissedNext;
        lazer[lane] = default;
        if (!consumed) return;
        if (!Remaining(lane)[0].IsHold) cursors[lane]++;
        else
        {
            heads[lane] = Grade.Miss;
            brokenAt[lane] = at;
        }
    }

    private void ScoreSustain(in Note note, bool held)
    {
        Result = Result.Sustain(held);
        Analysis?.DanSongs?.Sustain(note.StartMs, held);
    }

    private void FinishSustain(in Note note, double at, bool held)
    {
        if (Rules.ScoresSustains) ScoreSustain(note, held);
        if (held)
        {
            if (Rules.ScoresSustains)
            {
                Health.SustainHeld();
                ScoreChanged?.Invoke(at, Score);
                Analysis?.Timeline.Point(at, Result.Accuracy, Health.Value);
            }
            return;
        }
        int lane = note.Lane;
        Misses?.Add((int)Math.Round(at));
        Result = Result.DropHold();
        HoldDropped?.Invoke(note, at);
        Analysis?.DanSongs?.DropHold(at);
        ScoreChanged?.Invoke(at, Score);
        Health.Apply(Grade.Miss, Result);
        Analysis?.Holds.Drop(lane);
        Analysis?.Lanes[lane].Record(Grade.Miss, true);
        Analysis?.Timeline.Point(at, Result.Accuracy, Health.Value);
        LastGrade = Grade.Miss;
        LastName = "DROP";
        LastHitMs = at;
        MistakeAt?.Invoke(at);
    }

    internal void Record(Grade grade, double at, in Note note, bool tail = false, double? error = null)
    {
        int objectTime = tail ? note.EndMs : note.StartMs;
        bool hitMine = note.Kind == NoteKind.Mine;
        // Timed difficulty is indexed by heads. Out-of-order hits cannot
        // rewind it, and releasing a long note early cannot unlock future rows.
        if (!hitMine) FurthestHeadMs = Math.Max(FurthestHeadMs, note.StartMs);
        O2?.Record(grade);
        int previousMistakes = Result.Mistakes;
        Adaptive?.Apply(objectTime, at, grade);
        Result = Result.Add(grade, Rules, error ?? at - objectTime, hitMine);
        // Missed heads and holds already over at the press have no pending sustain deadline.
        if (Rules.ScoresSustains && note.IsHold && (grade == Grade.Miss || tail || at >= note.EndMs))
            ScoreSustain(note, grade != Grade.Miss);
        if (!hitMine) NoteJudged?.Invoke(note.Lane, grade, at);
        bool mistake = grade == Grade.Miss || Result.Mistakes > previousMistakes;
        if (MistakeAt != null && (mistake || Rules.BreaksCombo(grade))) MistakeAt(at);
        if (mistake) Misses?.Add(objectTime);
        Analysis?.Record(note, grade, tail, mistake);
        Analysis?.DanSongs?.Record(objectTime, grade, Rules, error ?? at - objectTime, hitMine);
        ScoreChanged?.Invoke(at, Score);
        if (hitMine)
        {
            TriggeredMines++;
            MineTriggered?.Invoke(note);
        }
        Health.Apply(grade, Result, hitMine, note.MineDamage);
        Analysis?.Timeline.Point(at, Result.Accuracy, Health.Value);
        LastGrade = grade;
        LastName = hitMine && Rules.UsesClosestRow ? "MINE" : Rules.GradeName(grade);
        LastHitMs = at;
    }
}
