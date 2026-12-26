using System.Diagnostics;
using YokkoNeko.Runtime.Play;

internal static class KeyExerciseChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Key test: " + label);
    }

    public static void Run()
    {
        foreach (int limit in new[] { 50, 100, 200 }) Repeats(limit);
        Hold();
    }

    private static void Repeats(int limit)
    {
        using var probe = new KeyProbe(null, new int[4], limit);
        long gap = Stopwatch.Frequency * limit / 1000;
        long t = 0;
        probe.Engine(new(t, 0, true));
        probe.Engine(new(t, 0, true));
        probe.Engine(new(++t, 0, false));
        probe.Engine(new(t, 1, true));
        Check(probe.Exercises.Repeats == 0, "ignore duplicate downs and other lanes");

        void Repeat(long delay)
        {
            t += delay;
            probe.Engine(new(t, 0, true));
            probe.Engine(new(++t, 0, false));
        }

        Repeat(gap);
        Repeat(gap - 1);
        Check(probe.Progress(0, t + gap) is { Chain: 2, GapExpired: false, RapidComplete: false },
            "release limit is inclusive");
        Check(probe.Progress(0, t + gap + 1) is { Chain: 0, BestChain: 2, GapExpired: true },
            "expiry preserves the best streak");
        Repeat(gap + 1);
        Repeat(0);
        Check(probe.Progress(0, t) is { Chain: 1, BestChain: 2, RapidComplete: false },
            "separated bursts cannot complete the goal");
        Repeat(0);
        Repeat(gap);
        Check(probe.Progress(0, t) is { Chain: 3, BestChain: 3, RapidComplete: true } &&
            probe.Exercises.Repeats == 5 && probe.Progress(1, t).BestChain == 0,
            "per-key streak and total repeats are independent");
    }

    private static void Hold()
    {
        using var probe = new KeyProbe(null, new int[16]);
        var trial = probe.Exercises;
        long target = 2 * Stopwatch.Frequency;
        for (int i = 0; i < 16; i++) probe.Engine(new(i, i, true));
        long t = target + 14;
        Check(probe.Progress(0, t).HoldComplete && !trial.ChordComplete(t),
            "chord starts on the last key");
        probe.Engine(new(t, 15, false));
        probe.Engine(new(t, 15, true));
        Check(probe.Progress(15, t) is { EarlyUps: 1, Hold: 0, HoldComplete: false } &&
            trial.InterruptedLane == 15 && trial.BestChord(t) == target - 1 &&
            !trial.ChordComplete(t + target - 1), "one-tick interruption restarts a chord");
        t += target;
        Check(trial.ChordComplete(t) && probe.Progress(15, t).HoldComplete, "live hold at two seconds");
        probe.Engine(new(t, 15, false));
        Check(trial.ChordComplete(t) && trial.InterruptedLane == -1 && probe.Progress(15, t).EarlyUps == 1,
            "release on target is stable");
        probe.Engine(new(++t, 15, true));
        probe.Engine(new(++t, 3, false));
        probe.Engine(new(++t, 5, false));
        Check(!trial.ChordComplete(t) && trial.InterruptedLane == 3 && trial.BestChord(t) == target,
            "first break after a successful chord is still reported");
    }
}
