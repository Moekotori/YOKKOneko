using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

static class O2JamChecks
{
    private static readonly JudgementProfile normal = JudgementProfile.Preset(JudgeStyle.O2Jam);

    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception("O2Jam " + why);
    }

    public static void Run()
    {
        var choice = new JudgementSelection();
        const string old = """
            {"Version":2,"Selected":"Ez2Ac","Variants":["Neko","Bms5","OsuLazer","MalodyV","Etterna","Quaver","Ez2Ac"],
             "JudgeTails":true,"MinesEnabled":false,"PresetOd":[null,null,null,null,null,null,null,null,null,null,null]}
            """;
        Check(choice.Load(old) && choice.Active.Style == JudgeStyle.Ez2Ac, "pre-O2 settings");
        choice.SelectFamily(JudgeFamily.O2Jam);
        choice.Context(new(8), null, bpm: 180);
        Check(!choice.SetOd(70) && choice.DisplayOd == null && choice.Active.Style == JudgeStyle.O2Jam &&
            choice.Preview.Windows.Perfect.Late == 7500d / 180 && choice.Preview.WindowsAtBpm(40).Perfect.Early == 100,
            "context preview, clamped BPM and no OD");
        choice.SelectStyle(JudgeStyle.O2JamHard);
        var restored = new JudgementSelection();
        Check(restored.Load(choice.Save()) && restored.Active == choice.Active, "settings round trip");
        var rules = new JudgementRules(normal);
        Check(rules.Windows.Rate(-62.5) == Grade.Perfect && rules.Windows.Rate(62.501) == Grade.Great &&
            rules.Windows.Rate(187.5) == Grade.Great && rules.Windows.Rate(187.501) == Grade.Good &&
            rules.Windows.Rate(31250d / 120) == Grade.Good && rules.Windows.Rate(261) == Grade.Miss,
            "inclusive COOL, GOOD, BAD, MISS");
        var dt = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5);
        Check(new JudgementRules(normal, 9, dt).WindowsAtBpm(150).Perfect.Late == 75, "rate applied once");
        foreach (var (style, life) in new[] { (JudgeStyle.O2JamEasy, .95), (JudgeStyle.O2Jam, .96), (JudgeStyle.O2JamHard, .97) })
        {
            var miss = new Judgement(new(4, [new(0, 1000, 1000)]), profile: JudgementProfile.Preset(style));
            miss.Advance(1500);
            Check(miss.Health.Enabled && Math.Abs(miss.Health.Value - life) < 1e-10, "life " + style);
        }
        var overridden = new Judgement(new(4, [new(0, 1000, 1000)]), new([ManiaModId.IidxHardGauge]), normal);
        overridden.Apply(new(1000, 0, true));
        Check(overridden.O2 is { Enabled: false, Streak: 0 }, "gauge override disables pills");
        Timing();
        Pills();
        Jam();
        Classic();
    }

    private static void Timing()
    {
        var tempo = new ChartTiming([new(0, 500), new(1050, -25), new(1150, 250), new(3000, 1000)]);
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(1, 1000, 2000), new(2, 2000, 2000),
            new(3, 3000, 3000)], tempo);
        var judge = new Judgement(chart, profile: normal) { Timings = new() };
        judge.Apply(new(1000, 1, true));
        judge.Advance(1149.9);
        Check(judge.Result.Miss == 0, "inherited SV has no effect");
        judge.Advance(1150);
        Check(judge.Result.Miss == 1 && judge.LastHitMs == 1150, "jump closes an already late window");
        judge.Apply(new(2050, 1, false));
        judge.Apply(new(2050, 2, true));
        judge.Apply(new(3070, 3, true));
        Check(judge.Result is { Count: 5, Perfect: 3, Great: 1, Miss: 1 } && judge.Score == 700000,
            "tail retains press BPM, next head uses current BPM");
        Span<HitTiming> samples = stackalloc HitTiming[4];
        judge.Timings.CopyRecent(samples);
        var axis = new HitErrorScale(judge.Rules);
        Check(Math.Abs(axis.Position(samples[2]) - 2 * axis.Position(samples[1])) < 1e-10, "HUD projects actual timing");
        var broken = new Judgement(chart, profile: normal);
        broken.Apply(new(1000, 1, true));
        broken.Apply(new(1300, 1, false));
        broken.Apply(new(1700, 1, true));
        broken.Apply(new(2000, 1, false));
        Check(broken.Result is { Count: 3, Miss: 2 }, "broken tail cannot be rescued");
        var repeat = new Judgement(new(4, [new(0, 1000, 3000), new(1, 1600, 1600)]), profile: normal);
        repeat.Apply(new(1000, 0, true));
        repeat.Apply(new(1200, 0, false));
        Check(repeat.O2?.Streak == 0, "early break resets COOL streak");
        repeat.Apply(new(1600, 1, true));
        repeat.Apply(new(1700, 0, true));
        repeat.Apply(new(1800, 0, false));
        Check(repeat.Result.Combo == 1, "one hold body cannot break combo twice");
        var last = new PlayChart(4, [new(0, 1000, 1000)], new([new(0, 400), new(1100, 800)]));
        var wide = new Judgement(last, profile: normal);
        wide.Apply(new(1350, 0, true));
        Check(wide.Result is { Good: 1, Mistakes: 1, Combo: 0 }, "slowing extends a pending window");
    }

    private static void Classic()
    {
        var pc = normal with { O2JamGrid = true };
        var rules = new JudgementRules(pc);
        var fractional = new Judgement(new(7, [new(0, 1000, 1000, 1000.4, 1000.4)]), profile: pc) { Timings = new() };
        fractional.Apply(new(1062.8, 0, true));
        Check(fractional.Result.Perfect == 1 && fractional.Timings.TryGetHitSince(0, out var hit) &&
            Math.Abs(hit.ErrorMs - 62.4) < .00001 && Math.Abs(hit.DynamicLimitMs - 31250d / 120) < .00001,
            "COOL boundary and timing rail use the unrounded OJN timestamp");
        Check(rules.Release.Late == 250 && rules.Windows.Late > 260 &&
            rules.Fingerprint != new JudgementRules(normal).Fingerprint, "separate PC release window and history");
        var timing = new ChartTiming([new(0, 500), new(1000, 250)]);
        var chart = new PlayChart(7, [new(0, 960, 960), new(1, 1000, 1600), new(2, 1000, 1600)], timing);
        var grid = new Judgement(chart, profile: pc);
        grid.Apply(new(1000, 1, true));
        grid.Apply(new(1000, 2, true));
        // 40ms at 120 + 11.25ms at 240 = 6 ticks. The outer release boundary is 24 ticks.
        grid.Apply(new(1011.25, 0, true));
        grid.Apply(new(1725, 1, false));
        grid.Apply(new(1725.001, 2, false));
        Check(grid.Result is { Perfect: 3, Good: 1, Miss: 1 } && grid.O2?.Score == 594, "tempo split, tail boundary, BAD and MISS");
        var score = new Judgement(new PlayChart(7, Enumerable.Range(1, 32)
            .Select(i => new Note(0, i * 500, i * 500))), profile: pc);
        score.Advance(800);
        Check(score.O2?.Score == 0, "score floor");
        for (int i = 2; i <= 31; i++)
        {
            double at = i * 500 + (i switch { 26 or 27 or 29 => 100, 30 or 31 => 210, _ => 0 });
            score.Apply(new(at, 0, true));
            score.Apply(new(at + 1, 0, false));
            if (i == 27) Check(score.O2 is { Score: 5000, JamCombo: 1 }, "24 COOL + 2 GOOD fill JAM");
            if (i == 29) Check(score.O2?.Score == 5315, "JAM adds 10 per COOL and 5 per GOOD");
            if (i == 30) Check(score.O2 is { Score: 5525, Rescues: 1 }, "pill keeps JAM bonus");
        }
        Check(score.O2 is { Score: 5529, JamCombo: 0 }, "BAD earns 4 and resets JAM");
        score.Advance(16500);
        Check(score.O2?.Score == 5519, "miss penalty");
    }

    private static void Jam()
    {
        var chart = new PlayChart(7, Enumerable.Range(1, 52).Select(i => new Note(0, i * 500, i * 500)));
        var judge = new Judgement(chart, profile: normal);
        for (int i = 1; i <= 51; i++)
        {
            int at = i * 500 + (i == 51 ? 210 : 100);
            judge.Apply(new(at, 0, true));
            judge.Apply(new(at + 1, 0, false));
            if (i == 49) Check(judge.O2 is { JamCombo: 0, JamPoints: 4900 }, "GOOD adds 100 JAM");
            if (i == 50) Check(judge.O2 is { JamCombo: 1, JamPoints: 0, Score: 5000 }, "JAM threshold");
        }
        Check(judge.O2 is { JamCombo: 0, JamPoints: 0, MaxJam: 1 }, "BAD breaks JAM and keeps peak");
        judge.Advance(27000);
        Check(judge.O2 is { JamCombo: 0, JamPoints: 0, MaxJam: 1 }, "miss keeps peak");
    }

    private static void Pills()
    {
        var chart = new PlayChart(4, Enumerable.Range(1, 94).Select(i => new Note(0, 500 * i, 500 * i)));
        var judge = new Judgement(chart, profile: normal);
        List<PlayInput> edges = [];
        for (int i = 1; i <= 94; i++)
        {
            double at = 500 * i + (i > 90 ? 210 : 0);
            edges.Add(new(at, 0, true));
            edges.Add(new(at + 1, 0, false));
            judge.Apply(edges[^2]);
            judge.Apply(edges[^1]);
            if (i == 14) Check(judge.O2 is { Streak: 14, Pills: 0 }, "before award");
            if (i == 15) Check(judge.O2 is { Streak: 0, Pills: 1 }, "award");
            if (i == 90) Check(judge.O2?.Pills == 5, "cap");
        }
        Check(judge.O2 is { Rescues: 4, Pills: 1, Streak: 0, Score: 20120 } && judge.Score == 1000000 && judge.Result.Combo == 94,
            "rescue applies to score and combo");
        var replay = new PlayReplay(ChartFormat.OsuMania, "test", "", 4, normal, ManiaModSet.Empty, edges.ToArray(), true);
        var replayed = new ReplayStudy(chart, replay).Evaluate(normal, 0);
        Check(replayed.Result == judge.Result && replayed.O2 is { Rescues: 4, MaxJam: 3, JamPoints: 3800, Score: 20120 }, "identical replay");
    }
}
