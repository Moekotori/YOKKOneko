using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

static class PerformanceChecks
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception("Round analysis " + why);
    }

    public static void Run()
    {
        var chart = new PlayChart(4, [new(0, 1000, 2500), new(1, 1000, 1000), new(1, 1400, 1400),
            new(1, 1800, 1800), new(2, 2000, 2000), new(2, 2500, 2500)]);
        var profile = JudgementProfile.Preset(JudgeStyle.OsuLazer);
        PlayInput[] inputs = [new(990, 1, true), new(992, 0, true), new(1040, 1, false), new(1200, 0, false),
            new(1290, 0, true), new(1350, 0, false) { RegripCode = 2 }, new(1410, 1, true),
            new(1430, 1, false), new(2490, 0, false), new(2500, 2, true)];
        var fine = new Judgement(chart, profile: profile) { Analysis = new(1000, 2500) };
        double clock = 0;
        foreach (var edge in inputs)
        {
            while (clock + 7 < edge.TimeMs) fine.Advance(clock += 7);
            if (edge.RegripCode != 0)
            {
                fine.Advance(edge.TimeMs);
                fine.Resume(edge.RegripCode - 1);
            }
            else fine.Apply(edge);
            clock = edge.TimeMs;
        }
        fine.Advance(4000);
        var replay = new PlayReplay(ChartFormat.OsuMania, "test", "", 4, profile, ManiaModSet.Empty, inputs, true);
        var coarse = new ReplayStudy(chart, replay).Evaluate(profile, 0);
        var stats = fine.Analysis;
        Check(stats.Precision() == (4, 4, 10) && stats.Precision() == coarse.Analysis!.Precision() &&
            Math.Abs(stats.UnstableRate - 10 * stats.SpreadMs) < 1e-9, "rounded head precision across frame rates");
        var lane = stats.Lanes[1];
        Check(stats.Lanes.Length == 4 && lane is { Judgements: 3, Best: 2, Mistakes: 1 } &&
            lane.Timing is { Count: 2, Early: 1, Late: 1, MeanMs: 0, UnstableRate: 100 } &&
            lane.ErrorRate == 1d / 3 && stats.Lanes[3].Judgements == 0, "physical samples vs. deadlines");
        Check(stats.Holds is { EarlyDrops: 1, Regrips: 1, InsideTaps: 3, InsideErrors: 2 } &&
            stats.Holds.Press is { Count: 1, MeanMs: -8 } && stats.Holds.Release is { Count: 1, MeanMs: -10 },
            "missed taps during holds, physical releases and re-grips");
        Check(stats.Timeline.WorstLoss > 0 && stats.Timeline.WorstMs is > 2000 and < 2490 &&
            stats.Timeline.Samples()[^1].Life == fine.Health.Value &&
            stats.Timeline.Samples()[^1].Accuracy == fine.Result.Accuracy, "actual time of consecutive damage");
        Check(coarse.Result == fine.Result && coarse.Analysis!.Timeline.Samples().SequenceEqual(stats.Timeline.Samples()),
            "history independent of frame cadence");
        var none = new Judgement(chart, profile: profile) { Analysis = new(1000, 2500) };
        none.Advance(5000);
        Check(none.Analysis.Precision() == (0, 0, 0), "no precision samples for missed notes");
        Check(none.Analysis.Holds is { MissedHeads: 1, MissedTails: 1, InsideErrors: 3 } && none.Analysis.Hits == 0,
            "missed hold cannot hide taps or invent timing");
        var timeline = none.Analysis.Timeline;
        var samples = timeline.Samples(out int worst);
        Check(worst > 0 && samples[worst].At == timeline.WorstMs && samples[^1].At > chart.EndMs &&
            samples.Length <= 482 && samples.Select(p => p.At).SequenceEqual(samples.Select(p => p.At).Order()),
            "a late deadline keeps its exact time and worst-damage sample");
        var one = new Judgement(new(4, [new(0, 1000, 1000)]), profile: profile) { Analysis = new(1000, 1000) };
        one.Apply(new(975, 0, true));
        Check(one.Analysis.Precision() == (0, 0, 25), "wide single hit");
        int[] errors = [-30, -20, -11, -10, 0, 0, 10, 11, 19, 20];
        var taps = errors.Select((_, i) => new Note(0, 1000 + 300 * i, 1000 + 300 * i));
        var run = new Judgement(new(4, taps.ToArray()), profile: profile) { Analysis = new(1000, 3700) };
        for (int i = 0; i < errors.Length; i++)
        {
            run.Apply(new(1000 + i * 300 + errors[i], 0, true));
            run.Apply(new(1100 + i * 300, 0, false));
        }
        Check(run.Analysis.Precision() == (4, 9, 20), "inclusive windows and exact 90th percentile");
        Check(one.Analysis.Timeline.Samples() is [{ At: 975 }, { At: 975 }], "early edges precede the first object");
        CheckGrips();
        var stack = new PlayChart(4, [new(0, 0, 200), new(0, 0, 200), new(1, 0, 0)], allowStacks: true);
        var stacked = new Judgement(stack, profile: profile) { Analysis = new(0, 200) };
        stacked.Apply(new(0, 0, true));
        stacked.Apply(new(200, 0, false));
        Check(stacked.Analysis.Holds.Press.Count == 1 && stacked.Analysis.Holds.Release.Count == 1,
            "shared physical edges");
    }

    private static void CheckGrips()
    {
        var chart = new PlayChart(4, [new(0, 1000, 2000), new(0, 2100, 2100)]);
        Judgement Start(JudgeStyle style)
        {
            var judge = new Judgement(chart, profile: JudgementProfile.Preset(style)) { Analysis = new(1000, 2100) };
            judge.Apply(new(1000, 0, true));
            judge.Apply(new(1200, 0, false));
            return judge;
        }

        var recovered = Start(JudgeStyle.Etterna);
        recovered.Apply(new(1300, 0, true));
        recovered.Advance(2000);
        Check(recovered.Analysis!.Holds is { EarlyDrops: 0, Regrips: 1 } && recovered.Result.HoldDrops == 0,
            "a grace-period recovery does not break the hold");
        var lost = Start(JudgeStyle.Etterna);
        lost.Advance(2000);
        Check(lost.Analysis!.Holds is { EarlyDrops: 1, Regrips: 0 } && lost.Result.HoldDrops == 1,
            "expired sustain grace");
        var next = Start(JudgeStyle.OsuLazer);
        next.Apply(new(2100, 0, true));
        Check(next.Analysis!.Holds is { EarlyDrops: 1, Regrips: 0 }, "a new head is not a re-grip");
        var repeated = Start(JudgeStyle.OsuLazer);
        repeated.Apply(new(1350, 0, true));
        repeated.Apply(new(1500, 0, false));
        repeated.Apply(new(1600, 0, true));
        Check(repeated.Analysis!.Holds is { EarlyDrops: 1, Regrips: 2 }, "one broken body with two re-grips");
    }
}
