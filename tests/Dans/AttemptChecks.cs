using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static Checks;

static class AttemptChecks
{
    public static void Run(DanRules jinjin, DanRules ln)
    {
        // An apparent authored break overlaps a held key. The real rest starts after its tail.
        var chart = new PlayChart(4, [new(0, 1000, 7100), new(1, 4050, 4050), new(2, 7000, 7000),
            new(0, 10000, 10000), new(1, 12200, 12200), new(2, 14000, 14000)])
            { Breaks = [new(1300, 3700), new(7400, 9700)] };
        var songs = DanSegments.Find(chart, 2);
        Check(songs is [{ EndMs: 7100, Notes: 3, Holds: 1 }, { StartMs: 10000, Notes: 3 }], "split after held tail");
        Check(DanSegments.Find(new(4, [new(0, 1000, 1000), new(1, 1500, 1500)]), 4).Length == 1, "no fake cuts");
        DanAttempt Create(DanRules rules) => new(new("Two", rules, rules.ResolveMods(ManiaModSet.Empty), songs));
        var rest = Create(jinjin);
        Check(rest.DisplayAt(7399) == 1 && rest.DisplayAt(7400) == -2 && rest.DisplayAt(9700) == 2,
            "next song indicator and exclusive rest end");
        rest.Pause(7400);
        Check(!rest.Disqualified, "allowed in rest");
        rest.Pause(9700);
        Check(rest.Disqualified, "outside rest");
        var perfect = Create(ln);
        var judge = new Judgement(chart, perfect.Challenge.Mods, ln.Profile)
            { Analysis = new(chart.StartMs, chart.EndMs) { Dan = perfect } };
        Check(perfect.Verdict(judge) == DanVerdict.Incomplete, "partial attempt");
        foreach (var edge in new PlayInput[] { new(1000,0,true), new(4050,1,true), new(4060,1,false),
            new(7000,2,true), new(7020,2,false), new(7100,0,false), new(10000,0,true), new(10010,0,false),
            new(12200,1,true), new(12210,1,false), new(14000,2,true), new(14010,2,false) })
            judge.Apply(edge);
        judge.Advance(15000);
        Check(judge.Total == 7 && perfect.Scores[0].Judged == 4 && perfect.Scores[1].Judged == 3 &&
            perfect.Scores[0].Accuracy == 1 && perfect.Passed(judge), "ScoreV2 separate LN head and tail");
        perfect.Pause(8500);
        Check(perfect.Verdict(judge) == DanVerdict.Paused && !Create(ln).Disqualified, "pause and fresh retry");
    }
}
