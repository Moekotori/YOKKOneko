namespace YokkoNeko.Core.Play;

// Cool/Good/Bad use the first three compact YOKKO buckets. The rate is already
// accounted for by JudgementRules. SV points must not change these windows.
public sealed class O2JamState
{
    public const int Capacity = 5, CoolTarget = 15, JamTarget = 5000;
    public long Score { get; private set; }
    public int JamPoints { get; private set; }
    public int JamCombo { get; private set; }
    public int MaxJam { get; private set; }
    public bool Enabled { get; }
    public int Pills { get; private set; }
    public int Streak { get; private set; }
    public int Rescues { get; private set; }

    private readonly O2JamGrid? grid;
    private readonly ChartTiming timing;
    internal HitWindow HeadWindow { get; private set; }
    private readonly JudgementRules rules;
    private readonly HitWindows[] releases;
    private readonly (int Start, double Due)[] deadlines;

    internal O2JamState(PlayChart chart, JudgementRules rules)
    {
        Enabled = rules.O2Pills;
        this.rules = rules;
        timing = chart.Timing;
        if (rules.Profile.O2JamGrid) grid = new(timing, rules.O2Scale);
        releases = new HitWindows[chart.Keys];
        deadlines = new (int, double)[chart.Keys];
    }

    internal static double Bpm(double value) => double.IsFinite(value) && value > 0 ? Math.Max(75, value) : 120;

    internal HitWindows At(double at) => rules.WindowsAtBpm(60000 / timing.PeriodAt(at));
    internal HitWindows Tail(int lane) => releases[lane];

    // Resolve the first point at which a late key can no longer land. A BPM jump
    // inside a window can close it immediately. Frame boundaries are irrelevant.
    internal double Deadline(int lane, in Note note)
    {
        int start = note.StartMs;
        ref var entry = ref deadlines[lane];
        if (entry.Due != 0 && entry.Start == start) return entry.Due;
        if (grid != null)
        {
            entry = (start, Math.BitIncrement(start + grid.At(note, false).Late));
            return entry.Due;
        }
        double at = start;
        while (true)
        {
            double due = Math.Max(at, Math.BitIncrement(start + At(at).Late));
            double change = timing.NextPeriodChange(at);
            if (change >= due || due == at)
            {
                entry = (start, due);
                return due;
            }
            at = change;
        }
    }

    internal HitWindows HeadWindows(double at, in Note note) => grid?.At(note, false) ?? At(at);

    internal Grade Press(int lane, double at, in Note note)
    {
        int start = note.StartMs;
        var windows = HeadWindows(at, note);
        var grade = windows.RateAt(at, start);
        if (grade == Grade.Miss) return grade;
        HeadWindow = windows.Good;
        releases[lane] = grid != null && note.IsHold ? grid.At(note, true) : windows;
        return Assist(grade);
    }

    internal void Missed(int lane, in Note note)
    {
        releases[lane] = grid?.At(note, true) ?? At(note.StartMs);
        Streak = 0;
    }

    internal void BreakStreak() => Streak = JamPoints = JamCombo = 0;

    // Count finalized grades, including pill rescues and separately judged tails.
    // JAM stays independent of the normalized score used by local leaderboards.
    internal void Record(Grade grade)
    {
        // The note filling the meter still belongs to the preceding JAM.
        // A custom gauge disables pills but must not disable scoring.
        Score = Math.Max(0L, Score + (grade switch
        {
            Grade.Perfect => 200 + 10L * JamCombo,
            Grade.Great => 100 + 5L * JamCombo,
            Grade.Good => 4,
            _ => -10
        }));
        if (grade is not (Grade.Perfect or Grade.Great))
        {
            BreakStreak();
            return;
        }
        JamPoints += grade == Grade.Perfect ? 200 : 100;
        if (JamPoints < JamTarget) return;
        JamPoints = 0;
        MaxJam = Math.Max(MaxJam, ++JamCombo);
    }

    internal Grade Assist(Grade grade)
    {
        if (!Enabled) return grade;
        if (grade == Grade.Perfect)
        {
            if (++Streak == CoolTarget)
            {
                Streak = 0;
                Pills = Math.Min(Pills + 1, Capacity);
            }
        }
        else
        {
            Streak = 0;
            if (grade == Grade.Good && Pills > 0)
            {
                Pills--;
                Rescues++;
                return Grade.Perfect;
            }
        }
        return grade;
    }
}
