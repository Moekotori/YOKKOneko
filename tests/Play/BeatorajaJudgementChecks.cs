using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Core.Play.JudgeStyle;

internal static class BeatorajaJudgementChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("beatoraja " + label);
    }

    private static Judgement Judge(params Note[] notes) =>
        new(new PlayChart(7, notes), profile: new(Bms7, 2));

    public static void Run()
    {
        Windows();
        Combo();
        Holds();
        var mine = new Note(0, 1200, 1200) { Kind = NoteKind.Mine, MineDamage = 20 };
        var live = Judge(new(0, 1000, 1000), mine, new(0, 1300, 1300));
        live.Apply(new(1000, 0, true));
        live.Advance(1200);
        live.Apply(new(1220, 0, false));
        live.Apply(new(1300, 0, true));
        Check(live.Result is { MineHits: 1, ExScore: 4, Combo: 2, Count: 3, Accuracy: 1 } && live.Health.Value < 1,
            "mine only damages gauge");
        var skipped = Judge(mine, new(0, 1300, 1300));
        skipped.Apply(new(1190, 0, true));
        skipped.Apply(new(1199, 0, false));
        skipped.Advance(1300);
        Check(skipped.Result is { Good: 1, AvoidedMines: 1 }, "future mine does not mask a head");
        Console.WriteLine("PASS: beatoraja ranks, Combo, long notes and mines");
    }

    private static void Windows()
    {
        for (int rank = 0; rank <= 4; rank++)
        {
            double f = (rank + 1) * .25;
            var seven = new JudgementRules(new(Bms7, rank));
            var five = new JudgementRules(new(Bms5, rank));
            Check(seven.Windows == new HitWindows(new(20), new(60), new(150), new(220, 280)).Scale(f) &&
                seven.ScratchWindows == new HitWindows(new(30), new(70), new(160), new(230, 290)).Scale(f) &&
                five.Windows == new HitWindows(new(20), new(50), new(100), new(150)).Scale(f) &&
                five.ScratchRelease == new HitWindows(new(130), new(160), new(160), new(260)).Scale(f),
                $"window tables R{rank}");
        }
        var chart = ChartReader.Read("#BPM 120\n#DEFEXRANK 120\n#00015:01"u8, ".bms")!;
        var source = JudgementSource.From(chart);
        var menu = new JudgementSelection();
        var startup = menu.Request;
        Check(startup.Resolve(new(null, -1, 10), null) is { Style: Bms5, Level: 2 } &&
            startup.Resolve(new(null, -1, 7), null).Style == Bms7 &&
            startup.Resolve(new(null, 2, 9), null).Style == OsuLazer &&
            startup.Resolve(new(null, null, 5), null).Style == OsuLazer, "BMS defaults without RANK, PMS and DJMAX unchanged");
        menu.SelectStyle(OsuStable);
        menu.SetOd(73);
        var ordinary = menu.Active;
        menu.Context(source, null);
        Check(menu.Active == startup.Resolve(source, null) && menu.FollowsBmsKeys &&
            menu.Active is { Style: Bms5, BmsPercent: 90 } && menu.Preview.Windows.Great.Early == 45 &&
            menu.Preview.ScratchWindows.Perfect.Late == 27 && menu.Preview.Release.Good.Late == 180,
            "5K DEFEXRANK retains 90% in all windows");
        var request = menu.Request;
        var other = source with { Keys = 14 };
        menu.Context(other, null);
        Check(menu.Active == request.Resolve(other, null) && menu.Active.Style == Bms7 &&
            menu.Preview.Windows.Great.Late == 54, "follow source keys at launch");
        var copy = new JudgementSelection();
        Check(copy.Load(menu.Save()) && copy.Request.Resolve(source, null).Style == Bms5, "AUTO persists");
        menu.SelectStyle(Bms7);
        Check(copy.Load(menu.Save()) && copy.Request.Resolve(source, null).Style == Bms7, "manual table persists");
        var bmson = ChartReader.Read("""
            {"info":{"init_bpm":120,"judge_rank":90},"sound_channels":[{"name":"a.wav","notes":[{"x":1,"y":0}]}]}
            """u8, ".bmson")!;
        Check(request.Resolve(JudgementSource.From(bmson), null) == menu.Active, "BMSON percent is already absolute");
        menu.SelectStyle(OsuStable);
        Check(menu.Automatic && menu.SetOd(46) && copy.Load(menu.Save()) && copy.Active == ordinary &&
            copy.Request.Resolve(source, null) == menu.Active && request.Resolve(new(9), null) == ordinary,
            "manual rules and pinned OD stay separate across chart changes, launch and reload");
    }

    private static void Combo()
    {
        Judgement Pair() => Judge(new(0, 1000, 1000), new(0, 1120, 1120));
        var edge = Pair();
        Check(edge.Apply(new(1112.5, 0, true))?.StartMs == 1000 && edge.Result.Good == 1, "GOOD inclusive");
        var retry = Pair();
        var frame = retry.Visibility(0);
        Check(retry.Apply(new(1120, 0, true))?.StartMs == 1120 && retry.Result.Perfect == 1 &&
            !frame.Hidden(1) && retry.Hidden(0, 1) && !retry.Hidden(0, 0), "skip late BAD and publish visibility");
        retry.Apply(new(1125, 0, false));
        retry.Apply(new(1210, 0, true));
        Check(retry.Result is { Ok: 1, Mistakes: 1, Combo: 0, ExScore: 2 }, "skipped head still playable");
        var held = Judge(new(0, 1000, 1000), new(0, 1120, 1800));
        held.Apply(new(1120, 0, true));
        Check(held.HeldAhead(0, 1) && held.HeldEndIndex(0) == 0, "only later LN held");
        held.Advance(1211);
        Check(held.Result.Miss == 1 && held.Holding(0), "old head expires independently");
        held.Apply(new(1800, 0, false));
        Check(held.Result is { Miss: 1, Perfect: 1, Combo: 1 }, "later LN survives");

        var chart = new PlayChart(7, [new(0, 1000, 1000), new(0, 1120, 1120), new(0, 1500, 1500)]);
        PlayInput[] inputs = [new(1120, 0, true), new(1150, 0, false), new(1500, 0, true)];
        var profile = new JudgementProfile(Bms7, 2);
        var replay = new PlayReplay(YokkoNeko.Core.ChartFormat.Bms, "test", "", 7, profile, ManiaModSet.Empty, inputs);
        var live = new Judgement(chart, profile: profile);
        foreach (var input in inputs)
        {
            for (double t = Math.Max(0, live.TimeMs) + 17; t < input.TimeMs; t += 17) live.Advance(t);
            live.Apply(input);
        }
        var study = new ReplayStudy(chart, replay).Evaluate(profile, 0);
        Check(live.Result == study.Result && live.Result is { Perfect: 2, Miss: 1, Combo: 1 }, "live vs replay");
    }

    private static void Holds()
    {
        var drop = Judge(new Note(0, 1000, 2000));
        drop.Apply(new(1000, 0, true));
        drop.Apply(new(1200, 0, false));
        Check(drop.Result is { Ok: 1, Miss: 0, Count: 1 }, "LN early drop is BAD");
        var grip = Judge(new Note(0, 1000, 2000));
        grip.Apply(new(1000, 0, true));
        grip.Apply(new(1900, 0, false));
        Check(grip.Result.Count == 0 && !grip.NeedsRegrip(0), "early GREAT waits for LN end");
        grip.Apply(new(1950, 0, true));
        grip.Advance(2000);
        Check(grip.Result is { Count: 1, Perfect: 1 }, "re-grip cancels pending release");
        var chart = new PlayChart(7, [new(0, 1000, 2000)]) { HoldMode = BmsHoldMode.Charge };
        var miss = new Judgement(chart, profile: new(Bms7, 2));
        miss.Advance(1211);
        Check(!miss.Holding(0) && miss.Result.Miss == 2, "missed CN head settles both ends");
        var early = new Judgement(chart, profile: new(Bms7, 2));
        early.Apply(new(1000, 0, true));
        early.Apply(new(1200, 0, false));
        Check(early.Result is { Perfect: 1, Miss: 1 } && !early.Holding(0), "CN early drop is POOR");
        var five = new Judgement(chart, profile: new(Bms5, 2));
        five.Apply(new(1000, 0, true));
        five.Advance(2112.501);
        Check(five.Result.Miss == 1, "5KEY CN timeout uses head BAD");
    }
}
