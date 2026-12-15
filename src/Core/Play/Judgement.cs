using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public enum Grade { Perfect, Great, Good, Miss }
public readonly record struct PlayInput(double TimeMs, int Lane, bool Down);

public readonly record struct Result(int Perfect, int Great, int Good, int Miss, int Combo, int MaxCombo)
{
    public int Count => Perfect + Great + Good + Miss;
    public double Accuracy => Count == 0 ? 1 : Points / Count;
    internal double Points => (Perfect * 10 + Great * 7 + Good * 3) / 10.0;
    public int Score(int total) => (int)Math.Round(Points * 1_000_000 / total);

    internal Result Add(Grade grade)
    {
        int combo = grade == Grade.Miss ? 0 : Combo + 1;
        return new(Perfect + (grade == Grade.Perfect ? 1 : 0), Great + (grade == Grade.Great ? 1 : 0),
            Good + (grade == Grade.Good ? 1 : 0), Miss + (grade == Grade.Miss ? 1 : 0),
            combo, Math.Max(MaxCombo, combo));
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
    private readonly int[] cursors;
    private readonly Grade?[] heads;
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
        if (input.Down)
        {
            var grade = Rate(TimeMs - next.StartMs);
            if (grade == Grade.Miss) return null;
            if (next.IsHold && TimeMs < next.EndMs)
                heads[lane] = grade;
            else
                Finish(lane, grade, TimeMs);
            return next;
        }
        else if (heads[lane] is { } head)
        {
            var tail = Rate(TimeMs - next.EndMs);
            if (noRelease && tail != Grade.Miss) tail = Grade.Perfect;
            Finish(lane, (Grade)Math.Max((int)head, (int)tail), TimeMs);
        }
        return null;
    }

    // Re-grip held notes during the resume countdown. Other keys must be lifted before a new hit.
    public void Resume(int downMask)
    {
        pressed = downMask;
        for (int i = 0; i < chart.Keys; i++)
            if (!Failed && Holding(i) && !IsDown(i)) Finish(i, Grade.Miss, TimeMs);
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
                double due = Holding(i) ? notes[0].EndMs : Math.BitIncrement((double)notes[0].StartMs + good);
                if (due <= timeMs && due < deadline)
                {
                    deadline = due;
                    first = i;
                }
            }
            if (first < 0) break;
            Finish(first, heads[first] ?? Grade.Miss, deadline);
        }
        Adaptive?.Advance(timeMs);
    }

    private void Finish(int lane, Grade grade, double at)
    {
        if (Adaptive != null)
        {
            var note = Remaining(lane)[0];
            Adaptive.Apply(Holding(lane) ? note.EndMs : note.StartMs, at, grade);
        }
        cursors[lane]++;
        heads[lane] = null;
        Result = Result.Add(grade);
        Health.Apply(grade, Result);
        LastGrade = grade;
        LastHitMs = at;
    }
}
