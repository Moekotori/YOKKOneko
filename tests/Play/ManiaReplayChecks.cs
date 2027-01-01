using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Core.Play.JudgeStyle;

internal static class ManiaReplayChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Mania replay: " + message);
    }

    private static Judgement Run(JudgeStyle style, Note[] notes, params PlayInput[] inputs)
    {
        var chart = new PlayChart(4, notes);
        Judgement NewJudge() => new(chart, profile: JudgementProfile.Preset(style)) { ContinueAfterFailure = true };
        var coarse = NewJudge();
        var fine = NewJudge();
        double frame = 0;
        foreach (var edge in inputs)
        {
            while (frame <= edge.TimeMs)
            {
                fine.Advance(frame);
                frame += 5;
            }
            coarse.Apply(edge);
            fine.Apply(edge);
        }
        coarse.Advance(chart.EndMs + 1000);
        fine.Advance(chart.EndMs + 1000);
        Require(coarse.Result == fine.Result && coarse.Result.Count == coarse.Total, "frame-independent settlement");
        return coarse;
    }

    public static void Run()
    {
        var stable = JudgementProfile.Preset(OsuStable);
        var fast = new JudgementRules(stable, 9, new ManiaModSet([ManiaModId.DoubleTime]));
        var slow = new JudgementRules(stable, 9, new ManiaModSet([ManiaModId.HalfTime]));
        Require(fast.Windows.Perfect.Early == 24.5 && fast.Windows.Great.Early == 55.5 &&
            slow.Windows.Perfect.Early == 12.5, "stable uses real-time fixed-rate windows");
        var held = Run(OsuStable, [new(0, 1000, 1350), new(1, 1220, 1220)],
            new(1000, 0, true), new(1220, 1, true), new(1350, 0, false));
        Require(held.Result is { Perfect: 2, Count: 2, MaxCombo: 5, Combo: 5 }, "body adds combo only");
        var interrupted = Run(OsuStable, [new(0, 1000, 1600), new(1, 1050, 1050)],
            new(1000, 0, true), new(1600, 0, false));
        Require(interrupted.Result is { Perfect: 1, Miss: 1, MaxCombo: 5, Combo: 5 }, "tick order around an intervening miss");
        var locked = Run(OsuStable, [new(0, 1000, 1000), new(0, 1110, 1110)],
            new(910, 0, true), new(940, 0, false), new(970, 0, true), new(990, 0, false), new(1110, 0, true));
        Require(locked.Result is { Ok: 1, Perfect: 1, Miss: 0 }, "stable early hit locks to the start");
        var lost = Run(OsuStable, [new(0, 1000, 1200), new(0, 1240, 1240)],
            new(1000, 0, true), new(1025, 0, false), new(1240, 0, true), new(1260, 0, false));
        Require(lost.Result is { Miss: 1, Perfect: 1 }, "short LN cannot steal a later press");
        var recovered = Run(OsuStable, [new(0, 1000, 1200)],
            new(980, 0, true), new(990, 0, false), new(1020, 0, true), new(1200, 0, false));
        Require(recovered.Result.Good == 1, "early re-grip is capped at 200");
        var overhold = new Judgement(new PlayChart(4, [new(0, 1000, 1120)], overallDifficulty: 6.3),
            profile: stable);
        overhold.Apply(new(964, 0, true));
        overhold.Apply(new(1228, 0, false));
        Require(overhold.Result.Ok == 1, "integer late OK expiry precedes the release edge");
        var weight = new Result(1, 1, 0, 0, 0, 2) { Style = OsuStable };
        Require(weight.Accuracy == 1 && weight.LazerAccuracy == 605d / 610, "native and imported accuracy");

        var regrip = Run(OsuScoreV2, [new(0, 1000, 1800)],
            new(1000, 0, true), new(1200, 0, false), new(1500, 0, true), new(1800, 0, false));
        Require(regrip.Result is { Perfect: 1, Meh: 1, Combo: 1, MaxCombo: 1 }, "ScoreV2 re-grip caps tail at 50");
        var advanced = Run(OsuLazer, [new(0, 1000, 1000), new(0, 1080, 1080)],
            new PlayInput(1080, 0, true));
        Require(advanced.Result is { Perfect: 1, Miss: 1, Combo: 0, MaxCombo: 1 }, "hit before forced earlier miss");
        var stale = Run(OsuLazer, [new(0, 700, 700), new(0, 1000, 1500)],
            new(700, 0, true), new(1500, 0, false));
        Require(stale.Result is { Perfect: 1, Miss: 2 }, "a timed-out head cannot inherit the previous key");
        var missWindow = Run(OsuLazer, [new(0, 1000, 1700)],
            new(1000, 0, true), new(1480, 0, false), new(1600, 0, true), new(1700, 0, false));
        Require(missWindow.Result is { Perfect: 1, Miss: 1 }, "release within early MISS is final");
        var doubleBreak = Run(OsuLazer, [new(0, 1000, 2200), new(1, 1300, 1300)],
            new(1000, 0, true), new(1100, 0, false), new(1300, 1, true), new(1500, 0, true),
            new(1550, 0, false), new(1950, 0, true), new(2200, 0, false));
        Require(doubleBreak.Result is { Perfect: 2, Meh: 1, Combo: 2 }, "only one break per body");
        var shared = Run(OsuLazer, [new(0, 1000, 2000), new(0, 2130, 2130)],
            new(1000, 0, true), new(1200, 0, false), new(1980, 0, true), new(2000, 0, false));
        Require(shared.Result is { Perfect: 1, Meh: 1, Miss: 1, Combo: 1 }, "next early miss allows old release");
        var skipped = Run(OsuLazer, [new(0, 900, 1600), new(0, 1640, 1640)],
            new(900, 0, true), new(940, 0, false), new(1620, 0, true), new(1640, 0, false));
        Require(skipped.Result is { Perfect: 1, Great: 1, Miss: 1, Combo: 0 },
            "re-grip does not consume a valid following note");
        var sameMillisecond = new PlayChart(4, [new(0, 1000, 2000)], overallDifficulty: 8);
        var replay = new PlayReplay(YokkoNeko.Core.ChartFormat.OsuMania, "test", "", 4,
            JudgementProfile.Preset(OsuLazer), ManiaModSet.Empty, [new(1000, 0, true), new(2025, 0, false)]);
        var result = new YokkoNeko.Runtime.Play.ReplayStudy(sameMillisecond, replay).Evaluate(replay.Profile, 0).Result;
        var range = LazerTimingBounds.Measure(sameMillisecond, replay, result);
        Require(result is { Perfect: 1, Great: 1 } && range.Promotions[0] == 1 &&
            range.Contains([1, 1, 0, 0, 0, 0], [2, 0, 0, 0, 0, 0]) &&
            !range.Contains([1, 1, 0, 0, 0, 0], [0, 1, 1, 0, 0, 0]), "rounding is a bound, not a correction");
    }
}
