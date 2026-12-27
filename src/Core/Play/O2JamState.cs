namespace YokkoNeko.Core.Play;

// Cool/Good/Bad use the first three compact YOKKO buckets. The rate is already
// accounted for by JudgementRules. SV points must not change these windows.
public sealed class O2JamState
{
    public const int Capacity = 5, CoolTarget = 15;
    public bool Enabled { get; }
    public int Pills { get; private set; }
    public int Streak { get; private set; }
    public int Rescues { get; private set; }

    private readonly ChartTiming timing;
    private readonly JudgementRules rules;
    private readonly HitWindows[] releases;
    private readonly (int Start, double Due)[] deadlines;

    internal O2JamState(PlayChart chart, JudgementRules rules)
    {
        Enabled = rules.O2Pills;
        this.rules = rules;
        timing = chart.Timing;
        releases = new HitWindows[chart.Keys];
        deadlines = new (int, double)[chart.Keys];
    }

    internal static double Bpm(double value) => double.IsFinite(value) && value > 0 ? Math.Max(75, value) : 120;
    internal static HitWindows Ranges(double bpm, double factor) =>
        new HitWindows(new(7500 / bpm), new(22500 / bpm), new(31250 / bpm)).Scale(factor);

    internal HitWindows At(double at) => rules.WindowsAtBpm(60000 / timing.PeriodAt(at));
    internal HitWindows Tail(int lane) => releases[lane];

    // Resolve the first point at which a late key can no longer land. A BPM jump
    // inside a window can close it immediately. Frame boundaries are irrelevant.
    internal double Deadline(int lane, int start)
    {
        ref var entry = ref deadlines[lane];
        if (entry.Due != 0 && entry.Start == start) return entry.Due;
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

    internal Grade Press(int lane, double at, int start)
    {
        var windows = At(at);
        var grade = windows.RateAt(at, start);
        if (grade == Grade.Miss) return grade;
        releases[lane] = windows;
        return Assist(grade);
    }

    internal void Missed(int lane, int start)
    {
        releases[lane] = At(start);
        Streak = 0;
    }

    internal void BreakStreak() => Streak = 0;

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
