using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Core.Play.JudgeStyle;
using static YokkoNeko.Core.Mods.ManiaModId;

static class JudgementChecks
{
    private static readonly PlayChart tap = new(4, [new(0, 1000, 1000)]);
    private static readonly PlayChart hold = new(7, [new(6, 1000, 2000)]);
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("Judgement: " + what);
    }

    private static Judgement Hit(JudgementProfile profile, double error, ManiaModSet? mods = null)
    {
        var j = new Judgement(tap, mods, profile);
        j.Apply(new(1000 + error, 0, true));
        j.Advance(3000);
        return j;
    }

    private static Judgement Hold(JudgeStyle style, double press, double release, ManiaModSet? mods = null)
    {
        var j = new Judgement(hold, mods, JudgementProfile.Preset(style));
        j.Apply(new(1000 + press, 6, true));
        j.Apply(new(2000 + release, 6, false));
        j.Advance(4000);
        return j;
    }

    public static async Task Run()
    {
        var bms = JudgementProfile.Preset(Bms7);
        var stable = JudgementProfile.Preset(OsuStable);
        var lazer = JudgementProfile.Preset(OsuLazer);
        var malody = JudgementProfile.Preset(MalodyPc);
        var etterna = JudgementProfile.Preset(Etterna);
        Check(Hit(bms, 45).Score == 500000 && Hit(bms, 112.5).Result is { Good: 1, Combo: 1 } &&
            Hit(bms, -165).Result is { Ok: 1, Combo: 0 } && Hit(bms, 210).LastGrade == Grade.Ok, "BMS EX and BAD");
        var empty = new Judgement(tap, profile: bms);
        empty.Apply(new(765, 0, true));
        empty.Apply(new(800, 0, false));
        empty.Apply(new(1000, 0, true));
        Check(empty.Result is { EmptyPresses: 1, Count: 1, Perfect: 1 }, "BMS empty press keeps future note");
        var previous = new Judgement(tap, profile: new(Bms5, 2));
        previous.Apply(new(1000, 0, true));
        previous.Apply(new(1010, 0, false));
        previous.Apply(new(1150, 0, true));
        Check(previous.Result is { Count: 1, EmptyPresses: 1, Combo: 0 } && previous.LastName == "MISS",
            "5KEY empty press on previous note breaks combo without consuming a note");
        Check(Hit(stable, -136.5).Result.Meh == 1 && Hit(stable, 112.51).Result.Miss == 1 &&
            Hit(stable, 16.5).Result.Perfect == 1 && Hit(stable, 17).Result.Accuracy == 1, "stable late OK");
        var early = new Judgement(tap, profile: stable);
        early.Apply(new(826.5, 0, true));
        Check(early.Result.Miss == 1, "early miss consumes osu note");
        Check(Hit(lazer, 19.5).Result.Perfect == 1 && Hit(lazer, 20).Result.Accuracy == 300d / 305 &&
            Hit(lazer with { Level = 100 }, 14).Result.Great == 1, "lazer OD and points");
        var rate = new ManiaModSet([DoubleTime], fixedRateSpeedChange: 1.5);
        Check(Hit(lazer, 25, rate).Result.Perfect == 1 && Hit(stable, 25, rate).Result.Great == 1 &&
            Hit(malody, 40, rate).Result.Accuracy == .75, "speed uses one chart-time conversion");
        Check(Hit(malody, 110).Score == 250000 && Hit(new(MalodyV, 2), 45).Result.Perfect == 1 &&
            Hit(new(MalodyPro, 4), 20.01).Result.Great == 1, "Malody version and thresholds");
        Check(Hit(etterna, 0).Score == 1000000 && Hit(etterna, 18).Result.Accuracy < 1 &&
            Hit(etterna, 65).Score == 0 && Hit(new(Etterna, 9), 180).Result is { Meh: 1, Combo: 0 },
            "Wife3 and fixed W5");
        Check(Hold(Bms7, 0, -90).Result.Perfect == 1 && Hold(Bms7, 0, -100).Result.Great == 1,
            "BMS dedicated release thresholds");
        Check(Hold(OsuStable, 19, 19).Result.Perfect == 1 && Hold(OsuStable, 20, 0).Result.Great == 1 &&
            Hold(OsuStable, 0, 113).Result.Miss == 1, "stable combined LN");
        Check(Hold(OsuLazer, 0, 30).Result is { Perfect: 1, Great: 1 } &&
            Hold(OsuLazer, 0, 205).Result is { Perfect: 1, Miss: 1 } &&
            Hold(OsuLazer, 0, 300, new([NoRelease])).Result.Perfect == 2, "split tail and NR");
        Check(Hold(Etterna, 0, -250).Result is { Perfect: 1, HoldDrops: 0 } &&
            Hold(Etterna, 0, -251).Result is { Perfect: 1, HoldDrops: 1, Combo: 0 }, "hold life");
        var recovered = new Judgement(hold, profile: new(Etterna, 9));
        foreach (var e in new PlayInput[] { new(1000, 6, true), new(1200, 6, false), new(1450, 6, true) })
            recovered.Apply(e);
        recovered.Advance(2300);
        Check(recovered.Result is { Count: 1, Accuracy: 1 }, "Etterna re-grip");
        var traps = new PlayChart(4, [new(0, 100, 100), new(0, 200, 200), new(0, 300, 300),
            new(0, 400, 400), new(1, 500, 500) { Kind = NoteKind.Mine }]);
        var mine = new Judgement(traps, profile: etterna);
        foreach (int at in new[] { 100, 200, 300, 400 })
        {
            mine.Apply(new(at, 0, true));
            mine.Apply(new(at + 1, 0, false));
        }
        mine.Apply(new(425, 1, true));
        Check(mine.Result is { Count: 5, MineHits: 1, Miss: 0, Combo: 4, Accuracy: .125 } &&
            mine.Score == 125000 && mine.LastName == "MINE", "Wife3 mine subtracts 7 of 8 possible points");
        var pastMine = new Judgement(traps, profile: etterna);
        pastMine.Apply(new(501, 1, true));
        Check(pastMine.Result.AvoidedMines == 1, "Etterna cannot trigger a passed mine");
        var jacks = new PlayChart(4, [new(0, 1000, 1000), new(0, 1080, 1080)]);
        var nearest = new Judgement(jacks, profile: etterna);
        Check(nearest.Apply(new(1040, 0, true))?.StartMs == 1080 && nearest.Hidden(0, 1) &&
            nearest.Result.Count == 1, "equidistant Etterna tap favours later row and disappears");
        nearest.Apply(new(1041, 0, false));
        Check(nearest.Apply(new(1050, 0, true))?.StartMs == 1000 && nearest.Remaining(0).IsEmpty &&
            nearest.Result.Count == 2, "earlier tap remains hittable until its own deadline");
        var adjacent = new PlayChart(7, [new(6, 1000, 1000), new(6, 1060, 1100),
            new(6, 1120, 1120) { Kind = NoteKind.Mine }, new(6, 1130, 1130)]);
        foreach (var step in new[] { 1, 22, 5000 })
        {
            var sequence = new Judgement(adjacent, profile: etterna);
            sequence.Apply(new(1060, 6, true));
            Check(sequence.Holding(6) && sequence.HeldAhead(6, 1), "nearer hold selected");
            sequence.Apply(new(1099, 6, false));
            for (int time = 1100; time < 1130; time += step) sequence.Advance(time);
            sequence.Apply(new(1130, 6, true));
            Check(sequence.Result is { Count: 3, Perfect: 2, AvoidedMines: 1 }, "independent mine and hold deadlines");
            sequence.Advance(1300);
            Check(sequence.Result is { Count: 4, Miss: 1, Combo: 0 } && sequence.Remaining(6).IsEmpty,
                "skipped tap expires once after the later objects");
        }

        var editor = new JudgementSelection();
        editor.SelectStyle(OsuLazer);
        editor.Context(new(7.3), rate);
        Check(editor.SetWindow(0, false, 13.25, false) && editor.Active.Level == 73 &&
            editor.Preview.Windows.Perfect.Early == 19.875 && editor.SetRelease(125), "edit pins OD");
        var edited = editor.Active;
        Check(!editor.SetWindow(1, false, 10, false) && !editor.SetWindow(0, false, double.NaN, false) &&
            !editor.SetLevel(101) && editor.Active == edited, "invalid edits are atomic");
        editor.SelectStyle(Bms5);
        editor.SetLevel(1);
        editor.SetWindow(0, true, 8.75, true);
        editor.SetLevel(2);
        var copy = new JudgementSelection();
        Check(copy.Load(editor.Save()) && copy.Active == new JudgementProfile(Bms5, 2) &&
            !copy.Load("{bad") && !copy.Load(editor.Save().Replace("13.25", "-1")), "validated preferences");
        copy.SetLevel(1);
        Check(copy.Active.Custom?.Perfect == new HitWindow(8.75), "per-level memory");
        copy.ResetCurrent();
        Check(!copy.Active.Edited, "revert only this level");
        copy.SelectFamily(JudgeFamily.Osu);
        Check(copy.Active == edited, "per-variant memory");
        var smart = new JudgementSelection();
        Check(smart.Automatic && smart.Active == JudgementProfile.Default && !smart.CanReset,
            "automatic Neko uses standard windows until chart selection");
        var startup = smart.Request;
        smart.Context(new(9), null);
        Check(smart.Automatic && smart.WidthPercent == 90 && !smart.CanReset &&
            startup.Resolve(new(9), null) == smart.Active && Hit(smart.Active, 36).LastGrade == Grade.Perfect &&
            Hit(smart.Active, 36.01).LastGrade == Grade.Great, "first chart uses matched Neko windows without opening the editor");
        foreach (var (style, level) in new[] { (Bms7, 1), (Bms5, 2), (MalodyPc, 2), (MalodyV, 3),
                     (MalodyPro, 2), (Etterna, 5), (OsuStable, -1), (OsuLazer, -1) })
        {
            smart.SelectStyle(style);
            Check(smart.Automatic && smart.Active.Level == level && smart.Request.Resolve(new(9), rate) == smart.Active,
                $"OD9 to {style}");
        }
        smart.SelectStyle(Etterna);
        var request = smart.Request;
        smart.Context(new(4), null);
        Check(smart.Active.Level == 4 && request.Resolve(new(4), null).Level == 4 && request.Resolve(new(null), null).Level == 4,
            "resolve actual chart at launch, default on missing OD");
        smart.SetLevel(7);
        smart.Context(new(9), null);
        Check(!smart.Automatic && smart.Active.Level == 7 && smart.Request.Resolve(new(4), null).Level == 7,
            "manual choice stays pinned");
        smart.SetAutomatic(true);
        Check(smart.Active.Level == 5 && copy.Load(smart.Save()) && copy.Automatic, "restore automatic match");
        copy.Context(new(9), rate);
        Check(copy.Active.Level == 5 && copy.Preview.Windows.Great.Early == 45 * .84 * 1.5, "rate applied once");
        copy.SetAutomatic(false);
        Check(copy.Active.Level == 7, "previous manual level survives auto");
        copy.SetLevel(4);
        copy.SetAutomatic(true);
        Check(smart.Load(copy.Save()), "persist deliberate J4 even though J4 is the native default");
        smart.SetAutomatic(false);
        Check(smart.Active.Level == 4 && !smart.Automatic, "toggle restores deliberate J4");
        var adjustment = new ManiaModSet([DifficultyAdjust], difficultyAdjustOverallDifficulty: 9);
        Check(request.Resolve(new(3), adjustment).Level == 5, "explicit DA supplies the conversion OD");
        foreach (var mode in new[] { Neko, Quaver })
        {
            smart.SelectStyle(mode);
            smart.Context(new(9), null);
            Check(smart.Automatic && smart.WidthPercent == 90, "OD9 to width");
        }
        copy.ResetAll();
        var initial = new JudgementSelection().Save();
        Check(copy.Automatic && copy.WidthPercent == 90 && !copy.CanReset && copy.Save() == initial, "reset every override");
        var quick = new JudgementSelection();
        quick.Context(new(4), null);
        Check(quick.DisplayOd == 4 && quick.SetOd(90) && !quick.Automatic && quick.WidthPercent == 90 &&
            quick.Request.Resolve(new(2), null) == quick.Active, "OD pin matches Neko without changing ruleset");
        quick.Context(new(6), null);
        Check(quick.DisplayOd == 9 && copy.Load(quick.Save()) && copy.DisplayOd == 9 && copy.Active == quick.Active,
            "pinned OD survives chart changes and restart");
        Check(!quick.SetOd(-1) && !quick.SetOd(101) && quick.DisplayOd == 9, "reject invalid OD");
        quick.SetAutomatic(true);
        Check(quick.DisplayOd == 6 && quick.Automatic, "restore automatic OD");
        quick.SetAutomatic(false);
        Check(quick.DisplayOd == 9 && quick.SetWidth(125) && quick.DisplayOd == null, "native edit replaces pin");
        quick.SelectStyle(OsuLazer);
        Check(quick.SetOd(73) && quick.Active.Level == 73 && quick.Preview.OverallDifficulty == 7.3 &&
            quick.SetLevel(85) && quick.DisplayOd == 8.5, "OD pin shares the osu level with F6");
        quick.SelectStyle(Etterna);
        Check(quick.SetOd(90) && quick.Active.Level == 5 && quick.SetLevel(7) && !quick.MatchedByOd,
            "switch back to a native judge level");
        quick.ResetAll();
        Check(quick.Save() == initial && copy.Load(initial) && copy.Automatic && !copy.CanReset, "clears matched OD");
        static string Legacy(string levels, string edits = "[]") => $$"""
            {"Version":1,"Selected":"Neko","Variants":["Neko","Bms7","OsuStable","MalodyPc","Etterna","Quaver"],
             "Levels":[{{levels}}],"Edits":{{edits}},"Automatic":[false,true,true,true,true,true,true,true,true,true]}
            """;
        const string unpinned = "null,null,null,null,null,null,null,null,null,null";
        const string prefilled = "0,2,2,-1,-1,2,2,2,4,0";
        Check(copy.Load(Legacy(unpinned)) && copy.Automatic && copy.Save() == initial, "upgrade untouched Neko");
        Check(copy.Load(Legacy("null,null,null,-1,-1,null,null,null,null,null")) && copy.Save() == initial,
            "restore chart-follow markers from v1");
        Check(copy.Load(Legacy(prefilled)) && copy.Save() == initial, "upgrade prefilled defaults from the first editor");
        foreach (var oldLevels in new[] { unpinned, prefilled })
        {
            Check(copy.Load(Legacy(oldLevels, """[{"Style":"Neko","Level":0,"ReleasePercent":120}]""")) &&
                !copy.Automatic && copy.Active.ReleasePercent == 120, "preserve customized Neko during upgrade");
        }
        copy.ResetAll();
        copy.Context(new(null), null);
        copy.SetAutomatic(false);
        Check(copy.CanReset && smart.Load(copy.Save()) && !smart.Automatic && smart.WidthPercent == 100,
            "explicit standard Neko survives reload on OD9");
        copy.Context(new(9), null);
        copy.ResetAll();
        copy.SetAutomatic(false);
        smart.Context(new(4), null);
        Check(smart.Load(copy.Save()) && !smart.Automatic && smart.WidthPercent == 90,
            "manual Neko retains matched width across charts and reloads");
        copy.ResetAll();
        var ranked = ChartReader.Read("#BPM 120\n#RANK 1\n#PLAYLEVEL 12\n#00119:01"u8, ".bme")!;
        Check(ranked is { BmsRank: 1, PlayLevel: "12" } && ranked.Keys == 7, "BMS rank separate from level");
        copy.Context(new(null, ranked.BmsRank, ranked.Keys!.Value), null);
        copy.SelectStyle(Bms7);
        Check(copy.Active.Level == 1, "native BMS rank");
        copy.SelectStyle(OsuStable);
        Check(copy.Active.Level > 0 && copy.Automatic, "rank maps back to OD");
        copy.SelectStyle(Bms7);
        Check(copy.Active.Level == 1, "conversion always starts from original source");

        foreach (var style in Enum.GetValues<JudgeStyle>())
        {
            var preset = JudgementProfile.Preset(style);
            foreach (int level in Enumerable.Range(-1, 102))
            {
                var profile = preset with { Level = level };
                if (!profile.IsValid()) continue;
                var windows = new JudgementRules(profile).Windows;
                for (int i = 0; i < windows.Count; i++)
                {
                    var w = windows[i];
                    Check(Hit(profile, -w.Early).LastGrade == (Grade)i &&
                        (w.Late == 0 || Hit(profile, w.Late).LastGrade == (Grade)i), $"{profile.Label()} {i} exact edges");
                    Check(Hit(profile, -w.Early - .001).LastGrade != (Grade)i &&
                        (w.Late == 0 || Hit(profile, w.Late + .001).LastGrade != (Grade)i), $"{profile.Label()} {i} outside");
                }
            }
            foreach (int keys in new[] { 4, 7 })
            {
                var chart = new PlayChart(keys, [new(0, 0, 550), new(0, 550, 550),
                    new(1, 200, 200), new(1, 236, 236), new(2, 300, 320), new(2, 400, 400) { Kind = NoteKind.Lift },
                    new(3, 100, 500), new(3, 250, 600), new(3, 450, 450),
                    new(keys - 1, 900, 900) { Kind = NoteKind.Mine }], allowStacks: true);
                var inputs = ManiaBeatmapModTransformer.AutoInputs(chart, rate, preset);
                Result? reference = null;
                foreach (int step in new[] { 5, 33, 10000 })
                {
                    var judge = new Judgement(chart, rate, preset);
                    double frame = 0;
                    foreach (var input in inputs)
                    {
                        while (frame < input.TimeMs) { judge.Advance(frame); frame += step; }
                        judge.Apply(input);
                    }
                    judge.Advance(4000);
                    Check(judge.Result.Count == judge.Total && judge.Result.Perfect == judge.Total - 1 &&
                        judge.Result.Accuracy == 1 && (reference ??= judge.Result) == judge.Result,
                        $"{style} {keys}K replay {step} {judge.Result}");
                }
            }
        }

        await using var audio = new AudioSession(new Clock());
        var saved = new PlayReplay(ChartFormat.OsuMania, "chart", "fixture", 4, edited, ManiaModSet.Empty,
            [new(985, 0, true), new(1000, 0, false)]);
        var play = new PlaySession(tap, audio, new("silent", 0, "", 48000, 0), profile: bms, replay: saved);
        for (int retry = 0; retry < 2; retry++)
        {
            await play.StartAsync(false, default);
            play.Tick(4000, 1000);
            Check(play.Finished && play.Profile == edited && play.Judge.Result.Great == 1, "replay profile and retry");
            await play.StopAsync();
        }
        Console.WriteLine("Judgement checks passed");
    }
}
