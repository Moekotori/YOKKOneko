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

    private static void CheckLevels(ManiaModSet rate)
    {
        var menu = new JudgementSelection();
        menu.Context(new(9), null);
        menu.SelectStyle(Etterna);
        Check(menu.SetLevel(8) && !menu.Automatic && menu.Active.Level == 8 && menu.DisplayOd == null &&
            !menu.SetLevel(3) && !menu.SetLevel(10), "pin native Etterna level");
        var request = menu.Request;
        menu.Context(new(4), rate);
        Check(menu.Preview.Windows.Great.Early == 45 * .33 * 1.5 && menu.Active == request.Resolve(new(4), rate),
            "J8 follows playback rate, independent of chart OD");
        var copy = new JudgementSelection();
        Check(copy.Load(menu.Save()) && copy.Active == menu.Active && copy.SetOd(null) && copy.Automatic &&
            copy.Active.Level == 4 && request.Resolve(new(5), null).Level == 8, "load, reset and round snapshot");
        Check(menu.SetOd(90) && menu.Active.Level == 5 && menu.SetLevel(9) && menu.DisplayOd == null,
            "last selection replaces the previous OD or native level");
        foreach (var (style, value, label) in new[] { (Neko, 125, "125%"), (Quaver, 75, "75%"),
                     (MalodyV, 3, "D"), (Bms7, 0, "R0"), (Etterna, 7, "J7") })
        {
            menu.SelectStyle(style);
            Check(menu.SetLevel(value) && menu.Active.DifficultyLabel() == label &&
                menu.Request.Resolve(new(2), null) == menu.Active, $"native level {label}");
        }
        menu.Context(new(null, 2, 5, 90), null);
        Check(menu.FollowsBmsKeys && menu.SetLevel(4) && menu.Active is { Style: Bms5, Level: 4, BmsPercent: null } &&
            menu.Request.Resolve(new(null, 1, 7), null) is { Style: Bms7, Level: 4 }, "pinned RANK still follows keys");
        Check(menu.SetOd(null) && menu.Active.BmsPercent == 90, "restore original extended RANK");
        menu.Context(new(9), null);
        Check(menu.Active is { Style: Etterna, Level: 7 }, "ordinary chart retains J7");
        foreach (var style in new[] { OsuLazer, Ez2Ac, O2Jam })
        {
            menu.SelectStyle(style);
            Check(!menu.SetLevel(4), "no discrete level for OD or fixed rules");
        }
    }

    private static void CheckOptions(PlayChart traps, PlayChart adjacent)
    {
        var copy = new JudgementSelection();
        var selection = new JudgementSelection();
        selection.SetJudgeTails(false);
        selection.SetMinesEnabled(false);
        var request = selection.Request;
        selection.SelectStyle(Bms5);
        selection.SelectStyle(MalodyPro);
        var json = selection.Save();
        Check(copy.Load(json) && !copy.JudgeTails && !copy.MinesEnabled && copy.Active.Style == MalodyPro &&
            !copy.Load("{bad") && !copy.Load(json.Replace("Bms5", "Quaver")) && copy.Save() == json,
            "options persist and refusing invalid preferences is atomic");
        copy.SelectFamily(JudgeFamily.Bms);
        Check(copy.Active.Style == Bms5, "variant memory");
        copy.Context(new(9), null);
        copy.SetMinesEnabled(true);
        Check(copy.MinesEnabled && copy.Request.Resolve(new(null, 2, 5), null).MinesEnabled,
            "enable mines on an ordinary chart before switching to BMS");
        var disabled = request.Resolve(new(9), null);
        var native = JudgementProfile.Preset(OsuLazer);
        Check(disabled == (native with { JudgeTails = false, MinesEnabled = false }) &&
            disabled.ForChart(false).MinesEnabled && disabled.ForChart(true) == disabled &&
            ReferenceEquals(hold, hold.ForJudgement(disabled)), "capture options and ignore mines on an ordinary chart");
        Check(new JudgementRules(native).Fingerprint != new JudgementRules(native with { MinesEnabled = false }).Fingerprint &&
            new JudgementRules(native, mods: new([NoRelease])).Fingerprint !=
            new JudgementRules(native with { JudgeTails = false }).Fingerprint, "history distinguishes gameplay options");
        foreach (var style in new[] { OsuLazer, OsuScoreV2, OsuStable, Quaver, Bms7, Neko })
        {
            var profile = JudgementProfile.Preset(style) with { JudgeTails = false };
            var chart = style == Bms7 ? new PlayChart(7, [new(6, 1000, 2000)]) { HoldMode = BmsHoldMode.Charge } : hold;
            var held = new Judgement(chart, profile: profile);
            held.Apply(new(1000, 6, true));
            held.Advance(3000);
            Check(held.Total == 1 && held.Result is { Count: 1, Perfect: 1 } && !held.Holding(6), $"auto tail {style}");
            var dropped = new Judgement(chart, profile: profile);
            dropped.Apply(new(1000, 6, true));
            dropped.Apply(new(1100, 6, false));
            dropped.Advance(3000);
            Check(dropped.Result is { Count: 1, Miss: 1 }, $"disabled tail still requires holding {style}");
        }
        foreach (var style in new[] { OsuLazer, Etterna })
        {
            var profile = JudgementProfile.Preset(style) with { MinesEnabled = false };
            var safe = new Judgement(traps, profile: profile);
            safe.Apply(new(500, 1, true));
            Check(safe.Total == 4 && safe.TriggeredMines == 0 && safe.Result is { MineHits: 0, AvoidedMines: 0 },
                $"disabled mine never settles as a hit or dodge {style}");
            var next = new Judgement(adjacent, profile: profile);
            foreach (var input in ManiaBeatmapModTransformer.AutoInputs(adjacent, profile: profile)) next.Apply(input);
            next.Advance(3000);
            Check(next.Result.Count == next.Total && next.Result.Accuracy == 1 && next.TriggeredMines == 0 &&
                adjacent.HasMines && adjacent.Count == 4, $"adjacent note and original chart intact {style}");
        }
    }

    public static async Task Run()
    {
        ManiaReplayChecks.Run();
        Ez2AcChecks.Run();
        StepManiaChecks.Run();
        HeadPriorityChecks.Run();
        var bms = JudgementProfile.Preset(Bms7);
        var stable = JudgementProfile.Preset(OsuStable) with { IndependentHeadLock = true };
        var v2 = JudgementProfile.Preset(OsuScoreV2);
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
        Check(Hit(v2, 19.5).Result.Perfect == 1 && Hit(v2, 20).Result.Accuracy == 300d / 305 &&
            Hit(v2 with { Level = 100 }, 14).Result.Great == 1 && Hit(v2, -120).Result.Meh == 1 &&
            Hit(v2, 120).Result.Miss == 1 && Hit(lazer, 120).Result.Meh == 1, "ScoreV2 MAX and early-only 50");
        Check(Hit(v2 with { Level = 90 }, 15.5).Result.Perfect == 1 &&
            Hit(lazer with { Level = 90 }, 15.5).Result.Perfect == 1, "OD9 MAX does not round down to 14 ms");
        Check(Hold(OsuScoreV2, 0, 29.25).Result is { Perfect: 2, Combo: 2, ComboTicks: 0 } &&
            Hold(OsuScoreV2, 0, 30).Result is { Perfect: 1, Great: 1 } &&
            Hold(OsuScoreV2, 0, -180).Result.Meh == 1 && Hold(OsuScoreV2, 0, 180).Result.Miss == 1 &&
            Hold(OsuLazer, 0, 180).Result.Meh == 1, "ScoreV2 independent 1.5x tails without late 50");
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
            Hold(OsuStable, 0, 113).Result.Good == 1 && Hold(OsuStable, 0, -150).Result.Miss == 1,
            "stable combined LN, overhold and abandoned body");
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

        CheckOptions(traps, adjacent);
        CheckLevels(rate);
        var copy = new JudgementSelection();
        var smart = new JudgementSelection();
        Check(smart.Automatic && smart.Active.Style == OsuLazer && smart.JudgeTails && smart.MinesEnabled,
            "automatic osu!mania before chart selection");
        var lifeChart = new PlayChart(4, Enumerable.Range(0, 60).Select(i => new Note(i % 4, i * 200, i * 200)));
        var hp = new Judgement(lifeChart, profile: smart.Active);
        hp.Advance(13000);
        var safe = new Judgement(lifeChart, new([NoFail]), smart.Active);
        safe.Advance(13000);
        Check(hp.Health.Enabled && hp.Failed && !safe.Failed, "lazer health and No Fail");
        var startup = smart.Request;
        smart.Context(new(9), null);
        Check(smart.Automatic && smart.Preview.OverallDifficulty == 9 && smart.JudgeTails && smart.MinesEnabled &&
            startup.Resolve(new(9), null) == smart.Active, "first chart uses lazer OD");
        smart.SelectStyle(Neko);
        Check(Hit(smart.Active, 36).LastGrade == Grade.Perfect && Hit(smart.Active, 36.01).LastGrade == Grade.Great,
            "optional Neko windows still match OD");
        foreach (var (style, level) in new[] { (Bms7, 1), (Bms5, 2), (MalodyPc, 2), (MalodyV, 3),
                     (MalodyPro, 2), (Etterna, 5), (OsuStable, -1), (OsuScoreV2, -1), (OsuLazer, -1) })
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
        smart.Context(new(9), null);
        Check(smart.Active.Level == 5 && copy.Load(smart.Save()) && copy.Automatic, "restore automatic match");
        copy.Context(new(9), rate);
        Check(copy.Active.Level == 5 && copy.Preview.Windows.Great.Early == 45 * .84 * 1.5, "rate applied once");
        var adjustment = new ManiaModSet([DifficultyAdjust], difficultyAdjustOverallDifficulty: 9);
        Check(request.Resolve(new(3), adjustment).Level == 5, "explicit DA supplies the conversion OD");
        foreach (var mode in new[] { Neko, Quaver })
        {
            smart.SelectStyle(mode);
            smart.Context(new(9), null);
            Check(smart.Automatic && JudgementConversion.Width(smart.Active) == 90, "OD9 to width");
        }
        var quick = new JudgementSelection();
        quick.SelectStyle(Neko);
        quick.Context(new(4), null);
        Check(quick.DisplayOd == 4 && quick.SetOd(90) && !quick.Automatic && JudgementConversion.Width(quick.Active) == 90 &&
            quick.Request.Resolve(new(2), null) == quick.Active, "OD pin matches Neko without changing ruleset");
        quick.Context(new(6), null);
        Check(quick.DisplayOd == 9 && copy.Load(quick.Save()) && copy.DisplayOd == 9 && copy.Active == quick.Active,
            "pinned OD survives chart changes and restart");
        Check(!quick.SetOd(-1) && !quick.SetOd(101) && quick.DisplayOd == 9, "reject invalid OD");
        quick.SetOd(null);
        Check(quick.DisplayOd == 6 && quick.Automatic, "restore automatic OD");
        quick.SelectStyle(OsuLazer);
        Check(quick.SetOd(73) && quick.Active.Level == 73 && quick.Preview.OverallDifficulty == 7.3,
            "OD reference selects the corresponding built-in osu preset");
        quick.SelectStyle(Etterna);
        Check(quick.SetOd(90) && quick.Active.Level == 5 && !quick.Active.Edited,
            "OD reference selects a native Etterna preset");
        const string beforeV2 = """
            {"Version":2,"Selected":"OsuStable","Variants":["Neko","Bms7","OsuStable","MalodyPc","Etterna","Quaver","Ez2Ac","O2Jam"],
             "JudgeTails":true,"MinesEnabled":false,"PresetOd":[null,null,null,73,null,null,null,null,null,null,null,null,null,null]}
            """;
        Check(copy.Load(beforeV2) && copy.Active == (stable with { Level = 73, MinesEnabled = false }), "pre-ScoreV2 preferences");
        Check(copy.Request.Resolve(new(null, 1, 5), null) is { Style: Bms5, Level: 1, MinesEnabled: false },
            "legacy preferences start BMS on native AUTO and retain shared switches");
        copy.SelectStyle(OsuScoreV2);
        Check(copy.Automatic && copy.SetOd(86) && quick.Load(copy.Save()) && quick.Active.Style == OsuScoreV2 &&
            quick.DisplayOd == 8.6 && !quick.MinesEnabled, "ScoreV2 selection and independent OD persist");
        quick.SelectStyle(OsuStable);
        Check(quick.DisplayOd == 7.3, "stable OD survives switching");
        const string legacy = """
            {"Version":1,"Selected":"OsuStable","Variants":["Neko","Bms7","OsuStable","MalodyPc","Etterna","Quaver"],
             "Levels":[0,2,2,73,-1,2,2,2,9,0],"Edits":[{"Style":"OsuStable","Level":73,"ReleasePercent":120}],
             "Automatic":[false,true,true,false,true,true,true,true,false,true]}
            """;
        Check(copy.Load(legacy) && copy.Automatic && copy.Active == stable && copy.MinesEnabled && copy.JudgeTails &&
            !copy.Save().Contains("Edits"), "keep game version only, discard v1 window edits and pins");
        copy.SelectStyle(Etterna);
        Check(copy.Automatic && copy.Active.Level == 5, "inactive legacy styles cannot restore manual levels");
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
                    Check(judge.Result.Count == judge.Total && judge.Result.Perfect + judge.Result.Held == judge.Total - 1 &&
                        judge.Result.Accuracy == 1 && (reference ??= judge.Result) == judge.Result,
                        $"{style} {keys}K replay {step} {judge.Result}");
                }
            }
        }

        await using var audio = new AudioSession(new Clock());
        var manual = new PlaySession(tap, audio, new("silent", 0, "", 48000, 0), profile: etterna);
        Check(manual.ExitOnPause && !manual.TryPause(false) && manual.TryPause(true) && manual.Pauses == 0,
            "Etterna exits on manual pause but permits system suspension");
        var pausable = new PlaySession(tap, audio, new("silent", 0, "", 48000, 0), profile: etterna,
            plan: new() { NoPause = false });
        Check(!pausable.ExitOnPause && pausable.TryPause(false), "Etterna pause opt-out");
        var settings = new JudgementSelection();
        settings.Context(new(9), null);
        foreach (bool enabled in new[] { false, true })
        {
            settings.SetMinesEnabled(enabled);
            var selected = settings.Request.Resolve(new(null), null);
            var round = new PlaySession(traps, audio, new("silent", 0, "", 48000, 0), profile: selected);
            await round.StartAsync(false, default);
            Check(round.Chart.HasMines == enabled && round.Chart.Lane(1).Length == (enabled ? 1 : 0) &&
                (!enabled || round.Chart.Lane(1)[0].Kind == NoteKind.Mine), "mine toggle controls the rendered lane");
            round.Judge.Apply(new(500, 1, true));
            Check(round.Judge.TriggeredMines == (enabled ? 1 : 0), "mine visibility and judgement agree");
            await round.StopAsync();
        }
        // Historical replays can also include a release multiplier.
        var edited = lazer with { Level = 73, ReleasePercent = 125,
            Custom = new JudgementRules(lazer with { Level = 73 }).BaseWindows with { Perfect = new(13.25) } };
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
        var disabled = lazer with { JudgeTails = false, MinesEnabled = false };
        var trace = new PlayReplay(ChartFormat.Quaver, "chart", "fixture", 7, disabled, ManiaModSet.Empty,
            [new(1000, 6, true), new(1001, 6, false), new(1060, 6, true), new(1120, 6, false), new(1130, 6, true)]);
        var playback = new PlaySession(adjacent, audio, new("silent", 0, "", 48000, 0), profile: lazer, replay: trace);
        for (int retry = 0; retry < 2; retry++)
        {
            await playback.StartAsync(false, default);
            playback.Tick(4000, 1000);
            Check(playback.Finished && playback.Chart.Count == 3 && !playback.Chart.HasMines &&
                playback.Judge.Result is { Perfect: 3, Count: 3 } && playback.Judge.TriggeredMines == 0,
                "replay and retry restore disabled mines and tails on the rendered chart");
            await playback.StopAsync();
        }
        Console.WriteLine("Judgement checks passed");
    }
}
