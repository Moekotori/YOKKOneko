using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static Checks;

DanRules Identify(string title, string rank, int keys = 4, int? id = null, bool mobile = false) =>
    DanRuleBook.Identify(new(ChartFormat.OsuMania, title, "Various Artists", "Test", rank, keys,
        120, 0, 120, 60000, "test.wav", null, BeatmapSetId: id), JudgeStyle.OsuLazer, mobile).Rules;

var reform = Identify("Dan ~ REFORM ~", "1st");
Check(reform is { Target: 9600, Style: JudgeStyle.OsuStable, Pause: DanPause.Never }, "Reform regulations");
Check(Identify("translated", "INTRO-2nd", id: 1079991).Target == 9500, "Reform Intro");
Check(reform.Evaluate(.96) == DanVerdict.Clear && reform.Evaluate(.9599999) == DanVerdict.Below, "unrounded threshold");
var speed = new ManiaModSet([ManiaModId.DoubleTime, ManiaModId.Mirror], fixedRateSpeedChange: 1.25);
var locked = reform.ResolveMods(speed);
Check(locked.PlaybackRate == 1 && locked.Mods.SequenceEqual([ManiaModId.Mirror]) && speed.PlaybackRate == 1.25,
    "remove custom rate without mutating regular selection");
Check(reform.ResolveMods(new([ManiaModId.Nightcore])).PlaybackRate == 1.5, "standard NC");
foreach (var mod in new[] { ManiaModId.Autoplay, ManiaModId.NoFail, ManiaModId.Easy, ManiaModId.Random,
    ManiaModId.HalfTime, ManiaModId.NoRelease, ManiaModId.Key7, ManiaModId.DifficultyAdjust, ManiaModId.Cinema })
    Check(!reform.Allows(mod), $"disallowed {mod}");
var ln = Identify("4K LN Dan Courses v2", "8th Dan");
Check(Identify("My LN Challenge v2", "8th Dan").Family == DanFamily.Local, "generic LN pack keeps its own rules");
Check(ln.Target == 9700 && ln.ResolveMods(ManiaModSet.Empty).Contains(ManiaModId.ScoreV2), "LN v2");
var jinjin = Identify("Jinjin 7K Dan Course", "Regular 1", 7);
Check(jinjin.Target == 9600 && Identify("7K LN Dan", "3rd", 7, 450649).Target == 9500 &&
    Identify("Jinjin Dan Course", "Kyu", 7).Target == 9500, "Jinjin");
Check(Identify("RGVL ET Dan Course", "e1", 7).Pause == DanPause.Never, "ET exception");
var malody = Identify("Malody 4K Extra Dans v3", "Extra-1");
Check(malody is { Target: 9600, Profile: { Style: JudgeStyle.MalodyPc, Level: 1 } } &&
    malody.Allows(ManiaModId.Mirror), "Malody PC");
var mobile = Identify("Malody 4K Regular Dans v2", "Regular-2", mobile: true);
Check(malody.WithHalo(true).Profile.Level == 2 && malody.WithHalo(true).Evaluate(.96) == DanVerdict.Halo &&
    malody.WithHalo(true).ClearKey != malody.ClearKey && !mobile.WithHalo(true).Halo && !reform.WithHalo(true).Halo,
    "V3-only harder judgement has separate credit");
Check(Identify("Malody 4K Regular Dans v3", "Regular-2", mobile: true).WithHalo(true).Profile.Level == 4,
    "Malody V halo uses E");
Check(mobile is { Target: 9500, Profile: { Style: JudgeStyle.MalodyV, Level: 2 } } &&
    !mobile.Allows(ManiaModId.Mirror), "Malody mobile");
var high = Identify("Dan: Celestial -Singularity V-", "Song #1");
Check(high is { Required: 8, Easy: 6, Target: 9600 } &&
    high.Completion(5) == DanVerdict.Incomplete && high.Completion(6) == DanVerdict.Easy &&
    high.Completion(8) == DanVerdict.Hard && DanRules.Celestial(6, false).Target == 9700, "Celestial tiers");
var sign = Identify("Signicial Dan Intro", "Water");
Check(sign.Evaluate(.97, false) == DanVerdict.Prerequisite && sign.Evaluate(.98, false) == DanVerdict.Clear, "prerequisite");
var master = Identify("Signicial Dan Advanced", "Alpha");
Check(master.Evaluate(.96) == DanVerdict.Clear && master.Evaluate(.97) == DanVerdict.Overclear &&
    master.Evaluate(.995) == DanVerdict.Master && master.Evaluate(.93) == DanVerdict.Hp, "Signicial");
Check(Identify("星空段位", "七段 合格 94.50% 禁止暂停") is
    { Family: DanFamily.Local, Target: 9450, Pause: DanPause.Never }, "local constraints");
AttemptChecks.Run(jinjin, ln);
PackChecks.Run();
await BmsCourseChecks.Run();
await BmsImportChecks.Run();
await ArchiveImportChecks.Run();
await VolumeChecks.Run();
await CatalogChecks.Run();
Console.WriteLine("Dan rules, scoring and directory passed.");

static class Checks
{
    public static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
}
