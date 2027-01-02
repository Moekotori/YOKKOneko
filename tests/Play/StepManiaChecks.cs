using System.Text.Json.Nodes;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

static class StepManiaChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("StepMania: " + label);
    }

    public static void Run()
    {
        var menu = new JudgementSelection();
        menu.SelectStyle(JudgeStyle.Etterna);
        menu.SetLevel(7);
        menu.SetMinesEnabled(false);
        var legacy = JsonNode.Parse(menu.Save())!.AsObject();
        legacy.Remove("NoPause");
        foreach (string group in new[] { "Regular", "Bms", "O2Jam" })
            foreach (string key in new[] { "Variants", "PresetOd", "NativeLevel" })
            {
                var values = legacy[group]![key]!.AsArray();
                values.RemoveAt(values.Count - 1);
            }
        var saved = new JudgementSelection();
        Check(saved.Load(legacy.ToJsonString()) && saved.NoPause && !saved.MinesEnabled &&
            saved.Active == menu.Active, "upgrade old settings without losing pins");
        saved.SelectFamily(JudgeFamily.StepMania);
        Check(saved.Preview.Label == "StepMania J4" && saved.SetLevel(9) &&
            saved.Preview.Windows.Meh.Late == 36 && saved.Preview.Mine == new HitWindow(18) &&
            saved.Preview.HoldGraceMs == 50 && saved.Preview.RollMs == 100, "J9 scales all windows");
        saved.NoPause = false;
        Check(menu.Load(saved.Save()) && !menu.NoPause && menu.Active == saved.Active, "restore J9");
        menu.SelectFamily(JudgeFamily.Etterna);
        Check(menu.NoPause && menu.Active.Level == 7 && menu.Preview.Windows.Meh.Late == 180, "separate Etterna pin");

        legacy["EtternaNoPause"] = false;
        Check(menu.Load(legacy.ToJsonString()) && !menu.NoPause &&
            menu.Request.NoPauseFor(JudgeFamily.StepMania), "preserve Etterna opt-out independently");

        var profile = JudgementProfile.Preset(JudgeStyle.StepMania);
        var chart = new PlayChart(4, [new(0, 500, 500), new(1, 1000, 1500),
            new(2, 2000, 2000) { Kind = NoteKind.Mine }]);
        foreach (double error in new[] { -90.001, -90, 90, 90.001 })
        {
            var judge = new Judgement(chart, profile: profile);
            judge.Apply(new(530, 0, true));
            judge.Apply(new(1000, 1, true));
            judge.Apply(new(1250, 1, false));
            judge.Apply(new(2000 + error, 2, true));
            judge.Apply(new(2000 + error, 2, false));
            judge.Advance(3000);
            bool mine = Math.Abs(error) <= 90;
            Check(judge.Result is { Great: 1, Perfect: 1, Held: 1, Combo: 2 } &&
                judge.Result.Count == judge.Total && judge.TriggeredMines == (mine ? 1 : 0) &&
                judge.Score == (mine ? 666667 : 888889), "dance points and symmetric mine window");
        }
        var adjacent = new Judgement(new PlayChart(4, [new(0, 1000, 1000) { Kind = NoteKind.Mine },
            new(0, 1050, 1050)]), profile: profile);
        adjacent.Apply(new(1050, 0, true));
        adjacent.Advance(1500);
        Check(adjacent.Result is { Perfect: 1, AvoidedMines: 1, MineHits: 0 }, "tap wins over passed mine");
        var drop = new Judgement(chart, profile: profile);
        drop.Apply(new(1000, 1, true));
        drop.Apply(new(1249, 1, false));
        drop.Advance(3000);
        Check(drop.Result is { HoldDrops: 1, Held: 0, Count: 4 } && drop.Score == 333333, "dropped sustain");
        var miss = new Judgement(chart, profile: profile);
        miss.Advance(3000);
        Check(miss.Result.Count == miss.Total && miss.Score == 0, "missed head settles sustain");
    }
}
