using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

static class Ez2AcChecks
{
    private static readonly JudgementProfile fnex = JudgementProfile.Preset(JudgeStyle.Ez2Ac);
    private static readonly PlayChart hold = new(4, [new(0, 1000, 2000)]);

    public static void Run()
    {
        Preset();
        Points();
        Bodies();
        Replay();
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception("EZ2AC: " + reason);
    }

    private static void Preset()
    {
        const string old = """
            {"Version":2,"Selected":"MalodyV","Variants":["Neko","Bms5","OsuStable","MalodyV","Etterna","Quaver"],
             "JudgeTails":true,"MinesEnabled":false,"PresetOd":[null,null,null,71,null,null,85,null,null,null]}
            """;
        var selection = new JudgementSelection();
        Check(selection.Load(old) && selection.Active.Style == JudgeStyle.MalodyV && selection.DisplayOd == 8.5,
            "retain pre-FNEX version and OD choices");
        selection.Context(new(null, 3, 7), null);
        Check(selection.Active.Style == JudgeStyle.Bms7 && selection.FollowsBmsKeys, "BMS starts on AUTO after upgrade");
        selection.SelectFamily(JudgeFamily.Ez2Ac);
        var rules = selection.Preview;
        Check(selection.DisplayOd == null && !selection.SetOd(75) && selection.Active.Style == JudgeStyle.Ez2Ac &&
            !selection.Active.JudgeTails && !rules.TimedRelease && !rules.SplitHold && rules.NoRelease && rules.Release == default &&
            rules.Label == "EZ2AC FNEX", "FNEX has no OD or release target");
        selection.SetJudgeTails(false);
        var restored = new JudgementSelection();
        restored.Context(new(null, 3, 7), null);
        Check(restored.Load(selection.Save()) && restored.Active == selection.Active && restored.JudgeTails &&
            !restored.MinesEnabled, "FNEX round trip retains independent global choices");
        restored.Context(default, null);
        Check(restored.Active.Style == JudgeStyle.MalodyV, "BMS override leaves other charts unchanged");
        restored.SelectFamily(JudgeFamily.Osu);
        Check(restored.Active.Style == JudgeStyle.OsuStable && restored.Active.JudgeTails && restored.DisplayOd == 7.1,
            "restored osu variant, OD and tails");
        Check(new JudgementRules(fnex, 0).Fingerprint == new JudgementRules(fnex with { JudgeTails = true }, 10).Fingerprint &&
            new JudgementRules(fnex).Fingerprint != new JudgementRules(JudgementProfile.Default).Fingerprint,
            "scores share only equivalent timing");
        var dt = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5);
        var faster = new JudgementRules(fnex, 9, dt);
        Check(rules.Windows == new HitWindows(new(16.67), new(33.33), new(83.33), new(100)) &&
            faster.Windows == rules.Windows.Scale(1.5) && faster.EarlyMiss == 116.67 * 1.5 &&
            faster.LateTimeout == 150 && faster.Fingerprint != rules.Fingerprint, "scale exactly once");
    }

    private static void Points()
    {
        var taps = new PlayChart(4, Enumerable.Range(1, 5).Select(i => new Note(0, i * 1000, i * 1000)));
        var judge = new Judgement(taps, profile: fnex) { Misses = new(taps.EndMs) };
        void Tap(int row, double error, string name, int points, int combo, double hp)
        {
            double at = row * 1000 + error;
            judge.Apply(new(at, 0, true));
            judge.Apply(new(at + 1, 0, false));
            Check(judge.LastName == name && judge.Result.Combo == combo && judge.Result.Count == row &&
                judge.Score == (int)Math.Round(points * 1_000_000d / 1500) &&
                judge.Result.Accuracy == points / (row * 300d) &&
                judge.MaximumAccuracy == (points + (5 - row) * 300) / 1500d &&
                Math.Abs(judge.Health.Value - hp) < 1e-9, $"{name} points, ACC, ceiling, life and combo");
        }

        judge.Apply(new(883.32, 0, true));
        judge.Apply(new(883.325, 0, false));
        Check(judge.Result.Count == 0 && judge.Health.Enabled, "empty press before FAIL");
        Tap(1, 100, "MISS", 0, 1, .97);
        Tap(2, 16.67, "KOOL", 300, 2, .974);
        Tap(3, -33.33, "COOL", 450, 3, .977);
        Tap(4, 83.33, "GOOD", 491, 4, .978);
        Tap(5, -116.67, "FAIL", 491, 0, .928);
        Check(judge.Result is { MaxCombo: 4, Perfect: 1, Great: 1, Good: 1, Ok: 1, Meh: 0, Miss: 1 },
            "five separate grades, MISS keeps combo and FAIL breaks it");
        Check(judge.Result.BaseScore(judge.Total) == (491, 1500) && judge.Result.Mistakes == 2 &&
            judge.Misses.Sections().Sum(s => s.Count) == 2, "review includes zero-point MISS and FAIL");
        var late = new Judgement(taps, profile: fnex);
        late.Advance(1100);
        Check(late.Result.Count == 0, "inclusive late MISS");
        late.Advance(Math.BitIncrement(1100d));
        Check(late.LastName == "FAIL" && late.Result.Count == 1, "automatic FAIL immediately past late MISS");

        var drain = new PlayChart(4, Enumerable.Range(1, 21).Select(i => new Note(0, i * 200, i * 200)));
        var failure = new Judgement(drain, profile: fnex);
        failure.Advance(5000);
        Check(failure.Failed && failure.Result.Miss == 20, "native life runs out");
        var noFail = new Judgement(drain, new([ManiaModId.NoFail]), fnex);
        noFail.Advance(5000);
        Check(!noFail.Failed && noFail.Result.Miss == 21 && noFail.Health.Value == 0, "No Fail override");
    }

    private static void Bodies()
    {
        var judge = new Judgement(hold, profile: fnex) { Timings = new() };
        judge.Apply(new(1025, 0, true));
        Check(judge.Result is { Count: 1, Perfect: 1, Combo: 1 } && judge.Score == 1_000_000 &&
            judge.Holding(0) && judge.LastName == "KOOL", "only COOL becomes KOOL at the head");
        judge.Apply(new(1250, 0, false));
        Check(judge.Result.Combo == 2 && !judge.Holding(0) && !judge.Remaining(0).IsEmpty, "release on tick");
        judge.Apply(new(1500, 0, true));
        judge.Advance(1800);
        Check(judge.Result.Combo == 4 && judge.Holding(0), "resume after the exact press tick");
        judge.Resume(0);
        judge.Advance(2100);
        Check(judge.Result is { Count: 1, Combo: 4, MaxCombo: 4, HoldDrops: 0 } && judge.Remaining(0).IsEmpty &&
            judge.LastHitMs == 1025 && judge.Health.Value == 1, "resume without a key, no tail damage or grade");

        Span<HitTiming> timings = stackalloc HitTiming[1];
        judge.Timings.CopyRecent(timings);
        Check(judge.Timings.Total == 1 && timings[0] is { Grade: Grade.Perfect, ErrorMs: 25 } &&
            judge.Result.ComboTicks == 3 && judge.Result.BaseScore(1) == (300, 300), "one timing sample, unscored pulses");

        foreach (var (error, name, combo) in new[] { (50, "GOOD", 8), (90, "MISS", 8), (-110, "FAIL", 0), (-130, "FAIL", 7) })
        {
            var run = new Judgement(hold, profile: fnex);
            run.Apply(new(1000 + error, 0, true));
            run.Advance(3000);
            Check(run.LastName == name && run.Result.Count == 1 && run.Result.Combo == combo && !run.Holding(0),
                $"hold offset {error} and pre-held recovery");
        }
        var paused = new Judgement(hold, profile: fnex);
        paused.Apply(new(1000, 0, true));
        paused.Advance(1125);
        paused.Resume(1);
        paused.Advance(2000);
        Check(paused.Result is { Count: 1, Combo: 8, ComboTicks: 7 },
            "unchanged re-grip on an exact pulse is continuous");

        var dense = new Judgement(new(4, [new(0, 1000, 1500), new(0, 1500, 2000), new(0, 2000, 2000)]),
            profile: fnex);
        dense.Apply(new(1000, 0, true));
        dense.Apply(new(1400, 0, false));
        dense.Apply(new(1470, 0, true));
        dense.Advance(1500);
        Check(dense.Result.Perfect == 2 && dense.Holding(0) && dense.Remaining(0)[0].StartMs == 1500,
            "an early LN strike is not swallowed by the previous tail");
        dense.Apply(new(1890, 0, false));
        var before = dense.Visibility(0);
        dense.Apply(new(1970, 0, true));
        Check(dense.Hidden(0, 2) && !before.Hidden(2) && dense.HeldEndIndex(0) == 2,
            "tapped heads disappear while the earlier LN remains visible, without changing a published frame");
        dense.Advance(2200);
        Check(dense.Result is { Count: 3, Perfect: 2, Great: 1, Combo: 9 } && dense.Score == 833333,
            "a following tap keeps its own COOL window while the previous hold is visible");

        var missed = new Judgement(hold, profile: fnex);
        missed.Apply(new(1400, 0, true));
        missed.Advance(2050);
        Check(missed.Result is { Miss: 1, Combo: 4, Count: 1 } && missed.Score == 0 && missed.Health.Value == .95,
            "re-grip after a timed-out head only earns subsequent combo");

        var chart = new PlayChart(7, [new(0, 1000, 2000), new(1, 1000, 1030), new(2, 1500, 2000)],
            new ChartTiming([new(0, 500), new(1200, -50), new(1500, 250)]));
        var auto = new Judgement(chart, profile: fnex);
        foreach (var edge in ManiaBeatmapModTransformer.AutoInputs(chart, profile: fnex)) auto.Apply(edge);
        auto.Advance(3000);
        Check(auto.Result is { Count: 3, Perfect: 3, Combo: 18 } && auto.Score == 1_000_000,
            "head BPM remains fixed across SV/BPM changes and a 30 ms LN earns one body pulse");
    }

    private static void Replay()
    {
        var chart = new PlayChart(4, [new(0, 1000, 2000), new(2, 1320, 1320), new(3, 2000, 2000)]);
        PlayInput[] take = [new(1018.5, 0, true), new(1375, 0, false), new(1470.5, 0, true),
            new(1670, 0, false) { RegripCode = 1 }, new(1850, 0, false) { RegripCode = 2 },
            new(2000, 0, false), new(2020, 3, true), new(2030, 3, false)];
        var dir = Directory.CreateTempSubdirectory("neko-ez2ac-");
        try
        {
            var store = new ReplayStore(dir.FullName);
            var id = store.Save("fnex", ChartFormat.OsuMania, 4, 15, fnex, ManiaModSet.Empty, take);
            var (replay, offset) = store.Open(id, "fnex", ChartFormat.OsuMania, 4);
            var study = new ReplayStudy(chart, replay);
            var simulated = study.Evaluate(study.Select(JudgeStyle.Ez2Ac, new(8), true), 0);
            Check(offset == 15 && study.Original == fnex && replay.Inputs.SequenceEqual(take) &&
                simulated.Result is { Count: 3, Perfect: 1, Great: 1, Miss: 1, Combo: 4, MaxCombo: 4 } &&
                simulated.Score == 500000, "native replay, fractional edges and resume masks");
            var race = study.Race(simulated.Score);
            Check(race != null && race.At(1018) == 0 && race.At(1018.5) == 333333 && race.At(1999) == 333333 &&
                race.At(2020) == 500000, "PB score changes on heads only");
            Check(study.Evaluate(fnex, 20).Score == 666667 && study.Evaluate(fnex, 0).Score == 500000,
                "offset recalculation does not mutate the recording");
            foreach (int frame in new[] { 3, 25, 5000 })
            {
                var live = new Judgement(chart, profile: fnex);
                int now = 0;
                foreach (var edge in take)
                {
                    while (now < edge.TimeMs) { live.Advance(now); now += frame; }
                    if (edge.RegripCode == 0) live.Apply(edge);
                    else { live.Advance(edge.TimeMs); live.Resume(edge.RegripCode - 1); }
                }
                live.Advance(3000);
                Check(live.Result == simulated.Result && live.Score == simulated.Score, $"frame step {frame}");
            }
        }
        finally { dir.Delete(true); }
    }
}
