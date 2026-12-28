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
        Check(ln.Profile.Style == JudgeStyle.OsuScoreV2 && ln.ClearKey == "LongNoteV2/0/9700/OsuLazer/Never",
            "ScoreV2 judgement retains existing course clears");
        var judge = new Judgement(chart, perfect.Challenge.Mods, ln.Profile)
            { Analysis = new(chart.StartMs, chart.EndMs) { DanSongs = perfect.Breakdown } };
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

        var breakdown = new DanSongScores(songs);
        var ordinary = new Judgement(chart, perfect.Challenge.Mods, ln.Profile)
            { Analysis = new(chart.StartMs, chart.EndMs) { DanSongs = breakdown }, ContinueAfterFailure = true };
        ordinary.Advance(9000);
        Check(breakdown.Scores[0] is { Judged: 4, Accuracy: 0 } && breakdown.Scores[1].Judged == 0,
            "missed song differs from an unplayed song");
        ordinary.Apply(new(9999, 0, true));
        ordinary.Apply(new(10010, 0, false));
        ordinary.Apply(new(12200, 1, true));
        ordinary.Advance(15000);
        Check(breakdown.Scores[1] is { Judged: 3, Mistakes: 1 } && breakdown.Scores[1].Accuracy == 2d / 3 &&
            ordinary.Result.Accuracy == 2d / 7, "early first hit belongs to song two, independent of overall accuracy");
    }
}
