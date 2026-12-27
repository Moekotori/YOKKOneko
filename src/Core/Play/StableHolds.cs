namespace YokkoNeko.Core.Play;

// ScoreV1 has one combined judgement at the tail. Its body adds only combo.
// This uses chart time, including with DT/HT, and never the renderer's frame rate.
internal sealed class StableHolds(int keys, StableFrameClock frames)
{
    private const int TickMs = 100;
    private readonly double[] next = new double[keys];
    private readonly double[] due = new double[keys];
    private readonly int[] ends = new int[keys];
    private int active;

    public void Start(int lane, in Note note, double press)
    {
        next[lane] = press + TickMs;
        due[lane] = frames.AtOrAfter(Math.Max(next[lane], note.StartMs));
        ends[lane] = note.EndMs;
        active |= 1 << lane;
    }

    public void Stop(int lane) => active &= ~(1 << lane);

    public int Advance(double through)
    {
        int total = 0;
        for (int mask = active; mask != 0; mask &= mask - 1)
        {
            int lane = System.Numerics.BitOperations.TrailingZeroCount((uint)mask);
            // A release excludes its own sample. A held key can still earn
            // a tick on the end row. Never invent updates across a sample gap.
            double limit = Math.Min(through, Math.BitIncrement((double)ends[lane]));
            if (due[lane] < limit && !frames.Sampled)
            {
                int count = 1 + (int)Math.Floor((Math.BitDecrement(limit) - next[lane]) / TickMs);
                total += count;
                next[lane] += count * TickMs;
                due[lane] = next[lane];
            }
            else while (due[lane] < limit)
            {
                // A sparse recording can only award one tick per held sample.
                total++;
                next[lane] += TickMs;
                due[lane] = frames.AtOrAfter(Math.Max(next[lane], Math.BitIncrement(due[lane])));
            }
            if (through > ends[lane]) Stop(lane);
        }
        return total;
    }

    public static double Deadline(in Note note, JudgementRules rules, bool started, bool down)
    {
        // On the late OK update stable processes expiry before the key edge.
        double last = note.EndMs + Math.Floor(rules.Release.Late);
        double head = note.StartMs + rules.Windows.Early;
        double tail = note.EndMs - rules.Release.Early;
        // Short LNs have overlapping head and tail windows. An early drop
        // still up at the tail window cannot be repaired by the next jack.
        if (!started) return Math.Min(last, Math.BitIncrement(head));
        if (!down && head >= tail) return Math.Min(last, Math.BitIncrement(tail));
        return last;
    }

    public double OverholdError(int end, JudgementRules rules)
    {
        double window = Math.Floor(rules.Release.Early);
        double sample = frames.AtOrAfter(end + window);
        return double.IsFinite(sample) ? sample - end : window;
    }

    public static Grade GradeAt(in Note note, JudgementRules rules, double press, double release, bool broken)
    {
        // A head in the early MISS band starts the hold with only 1 ms of
        // credit. A key held past late OK is settled as an overhold.
        if (press < -rules.Windows.Early) press = note.EndMs - note.StartMs - 1;
        var grade = rules.StableGrade(press, release);
        return broken && grade < Grade.Good ? Grade.Good : grade;
    }
}
