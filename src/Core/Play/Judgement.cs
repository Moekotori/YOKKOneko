using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public enum Grade { Perfect, Great, Good, Miss }
public readonly record struct PlayInput(double TimeMs, int Lane, bool Down);

public readonly record struct Result(int Perfect, int Great, int Good, int Miss, int Combo, int MaxCombo)
{
    public int AvoidedMines { get; init; }
    public int Count => Perfect + Great + Good + Miss + AvoidedMines;
    public double Accuracy => Count == AvoidedMines ? 1 : Points / (Count - AvoidedMines);
    internal double Points => (Perfect * 10 + Great * 7 + Good * 3) / 10.0;
    public int Score(int total) => total == AvoidedMines ? 1_000_000 :
        (int)Math.Round(Points * 1_000_000 / (total - AvoidedMines));

    internal Result Add(Grade grade)
    {
        int combo = grade == Grade.Miss ? 0 : Combo + 1;
        return new(Perfect + (grade == Grade.Perfect ? 1 : 0), Great + (grade == Grade.Great ? 1 : 0),
            Good + (grade == Grade.Good ? 1 : 0), Miss + (grade == Grade.Miss ? 1 : 0),
            combo, Math.Max(MaxCombo, combo)) { AvoidedMines = AvoidedMines };
    }
}

public sealed class Judgement
{
    private readonly PlayChart chart;
    private readonly double perfect, great, good, multiplier;
    private readonly bool noRelease;
    public ManiaHealthState Health { get; }
    public ManiaAdaptiveSpeedState? Adaptive { get; }
    public bool Failed => Health.Failed != Failure.None;
    public int Score => (int)Math.Round(Result.Score(chart.Count) * multiplier);

    public Judgement(PlayChart chart, ManiaModSet? mods = null)
    {
        this.chart = chart;
        mods ??= ManiaModSet.Empty;
        cursors = new int[chart.Keys];
        heads = new Grade?[chart.Keys];
        rollExpiry = new double[chart.Keys];
        if (chart.HasStacks)
        {
            stacks = new StackedLane?[chart.Keys];
            for (int i = 0; i < chart.Keys; i++)
                if (chart.StackSize(i) > 0) stacks[i] = new(chart.StackSize(i));
        }
        multiplier = mods.ScoreMultiplier;
        noRelease = mods.Contains(ManiaModId.NoRelease);
        Health = new(chart, mods);
        if (mods.HasAdaptiveSpeed) Adaptive = new(chart, mods.AdaptiveInitialRate);
        double scale = mods.HitWindowSpeedMultiplier / mods.HitWindowDifficultyMultiplier;
        double od = mods.EffectiveOverallDifficulty(chart.OverallDifficulty);
        if (mods.Contains(ManiaModId.Classic) && !mods.Contains(ManiaModId.ScoreV2))
        {
            double inverse = Math.Clamp(10 - od, 0, 10);
            perfect = Math.Floor(16 * scale) + .5;
            great = Math.Floor((34 + 3 * inverse) * scale) + .5;
            good = Math.Floor((67 + 3 * inverse) * scale) + .5;
        }
        else
        {
            // Keep Neko's original windows unless the player explicitly overrides OD.
            double shift = mods.DifficultyAdjustOverallDifficulty.HasValue ? 3 * (5 - od) : 0;
            perfect = (40 + shift) * scale;
            great = (85 + shift) * scale;
            good = (WindowMs + shift) * scale;
        }
    }

    public const int WindowMs = 135;
    public const int RollIntervalMs = 500;
    private readonly int[] cursors;
    private readonly Grade?[] heads;
    private readonly StackedLane?[]? stacks;
    private readonly double[] rollExpiry;
    private int pressed;
    public Result Result { get; private set; }
    public Grade LastGrade { get; private set; }
    public double LastHitMs { get; private set; } = double.NegativeInfinity;
    public double TimeMs { get; private set; } = double.NegativeInfinity;
    public bool IsDown(int lane) => (pressed & (1 << lane)) != 0;
    public bool Holding(int lane) => heads[lane].HasValue;
    public ReadOnlySpan<Note> Remaining(int lane) => chart.Lane(lane)[cursors[lane]..];

    private Grade Rate(double error)
    {
        double ms = Math.Abs(error);
        return ms <= perfect ? Grade.Perfect : ms <= great ? Grade.Great : ms <= good ? Grade.Good : Grade.Miss;
    }

    // Return only an accepted head. Consumers never infer a hit from key state or a rendered position.
    public Note? Apply(PlayInput input)
    {
        int lane = input.Lane;
        if ((uint)lane >= chart.Keys) throw new ArgumentOutOfRangeException(nameof(input));
        Advance(input.TimeMs);
        if (Failed || input.Down == IsDown(lane)) return null;
        pressed ^= 1 << lane;
        var notes = Remaining(lane);
        if (notes.IsEmpty) return null;
        var next = notes[0];
        if (next.Kind == NoteKind.Mine && input.Down && notes.Length > 1 && notes[1].Kind != NoteKind.Mine &&
            TimeMs >= (next.StartMs + notes[1].StartMs) * .5)
        {
            // A dense jack can put the next valid press inside the mine's late window.
            // A key held at the mine's row has already been caught by Advance().
            AvoidMine(lane);
            next = notes[1];
        }
        if (next.Kind == NoteKind.Mine)
        {
            if (input.Down && Math.Abs(TimeMs - next.StartMs) <= perfect) Finish(lane, Grade.Miss, TimeMs);
            return null;
        }
        if (next.Kind == NoteKind.Lift)
        {
            if (input.Down) return null;
            var lift = Rate(TimeMs - next.StartMs);
            if (lift == Grade.Miss) return null;
            Finish(lane, lift, TimeMs);
            return next;
        }
        if (next.Kind == NoteKind.Roll && Holding(lane))
        {
            if (!input.Down) return null;
            rollExpiry[lane] = TimeMs + RollIntervalMs;
            return next;
        }
        if (input.Down)
        {
            var grade = Rate(TimeMs - next.StartMs);
            if (grade == Grade.Miss) return null;
            if (stacks?[lane] is { } stack && stack.Begin(chart.Lane(lane), cursors[lane]))
            {
                heads[lane] = grade;
                CompleteTails(lane, stack, Math.Max(TimeMs, next.StartMs), TimeMs);
                return next;
            }
            if (next.IsHold && TimeMs < next.EndMs)
            {
                heads[lane] = grade;
                if (next.Kind == NoteKind.Roll) rollExpiry[lane] = TimeMs + RollIntervalMs;
            }
            else
                Finish(lane, grade, TimeMs);
            return next;
        }
        else if (heads[lane] is { } head)
        {
            if (stacks?[lane] is { Active: true } stack) ReleaseStack(lane, stack, false);
            else Finish(lane, ReleaseGrade(head, next.EndMs), TimeMs);
        }
        return null;
    }

    private Grade ReleaseGrade(Grade head, int end)
    {
        var tail = Rate(TimeMs - end);
        if (noRelease && tail != Grade.Miss) tail = Grade.Perfect;
        return (Grade)Math.Max((int)head, (int)tail);
    }

    private void CompleteTails(int lane, StackedLane stack, double through, double at)
    {
        var notes = chart.Lane(lane);
        while (!Failed && stack.Active && stack.NextEnd <= through)
        {
            ref readonly var note = ref notes[stack.Pop()];
            Record(heads[lane]!.Value, at, note.EndMs);
        }
        while (cursors[lane] < stack.After && notes[cursors[lane]].EndMs <= through)
            cursors[lane]++;
        if (!stack.Active) heads[lane] = null;
    }

    private void ReleaseStack(int lane, StackedLane stack, bool lost)
    {
        var notes = chart.Lane(lane);
        // An early release can only settle heads that the press already covered.
        // Later heads remain playable, including after an interrupted re-grip.
        double covered = Math.Max(TimeMs, notes[stack.First].StartMs);
        int next = stack.After;
        while (!Failed && stack.Active)
        {
            int index = stack.Pop();
            ref readonly var note = ref notes[index];
            if (note.StartMs > covered) next = Math.Min(next, index);
            else Record(lost ? Grade.Miss : ReleaseGrade(heads[lane]!.Value, note.EndMs), TimeMs, note.EndMs);
        }
        cursors[lane] = next;
        heads[lane] = null;
    }

    // Re-grip held notes during the resume countdown. Other keys must be lifted before a new hit.
    public void Resume(int downMask)
    {
        pressed = downMask;
        for (int i = 0; i < chart.Keys; i++)
            if (!Failed && Holding(i) && !IsDown(i) && Remaining(i)[0].Kind != NoteKind.Roll)
            {
                if (stacks?[i] is { Active: true } stack) ReleaseStack(i, stack, true);
                else Finish(i, Grade.Miss, TimeMs);
            }
    }

    // Resolve in deadline order across columns even after a long frame. Heads include the late
    // boundary, while a hold is complete at its tail before any simultaneous input.
    public void Advance(double timeMs)
    {
        if (!double.IsFinite(timeMs) || timeMs < TimeMs) throw new ArgumentOutOfRangeException(nameof(timeMs));
        TimeMs = timeMs;
        while (!Failed)
        {
            int first = -1;
            double deadline = double.PositiveInfinity;
            for (int i = 0; i < chart.Keys; i++)
            {
                var notes = Remaining(i);
                if (notes.IsEmpty) continue;
                ref readonly var note = ref notes[0];
                double due = note.Kind switch
                {
                    NoteKind.Mine => IsDown(i) ? note.StartMs : Math.BitIncrement(note.StartMs + perfect),
                    NoteKind.Roll when Holding(i) => Math.Min(note.EndMs, Math.BitIncrement(rollExpiry[i])),
                    _ when stacks?[i] is { Active: true } stack => stack.NextEnd,
                    _ => Holding(i) ? note.EndMs : Math.BitIncrement(note.StartMs + good)
                };
                if (due <= timeMs && due < deadline)
                {
                    deadline = due;
                    first = i;
                }
            }
            if (first < 0) break;
            if (stacks?[first] is { Active: true } active)
            {
                CompleteTails(first, active, deadline, deadline);
                continue;
            }
            ref readonly var next = ref Remaining(first)[0];
            if (next.Kind == NoteKind.Mine && !IsDown(first))
            {
                // Avoidance advances the lane without granting free combo, health or accuracy.
                AvoidMine(first);
                continue;
            }
            bool dropped = next.Kind == NoteKind.Roll && deadline < next.EndMs;
            Finish(first, dropped ? Grade.Miss : heads[first] ?? Grade.Miss, deadline);
        }
        Adaptive?.Advance(timeMs);
    }

    private void AvoidMine(int lane)
    {
        cursors[lane]++;
        Result = Result with { AvoidedMines = Result.AvoidedMines + 1 };
    }

    private void Finish(int lane, Grade grade, double at)
    {
        ref readonly var note = ref Remaining(lane)[0];
        Record(grade, at, Holding(lane) ? note.EndMs : note.StartMs);
        cursors[lane]++;
        heads[lane] = null;
    }

    private void Record(Grade grade, double at, int objectTime)
    {
        Adaptive?.Apply(objectTime, at, grade);
        Result = Result.Add(grade);
        Health.Apply(grade, Result);
        LastGrade = grade;
        LastHitMs = at;
    }
}
