using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;
using YokkoNeko.Runtime.Downloads;
using static Checks;

static class PackChecks
{
    public static void Run()
    {
        var empty = new DanDirectory([], JudgeStyle.OsuStable);
        var packs = empty.Packs;
        Check(empty.Entries.Length == 0 && packs.Missing("", 0, "").Length == DanPacks.All.Count,
            "Offline packs must not become playable rows");
        Check(packs.Series(7).Contains("Wild 7K") && !packs.Series(7).Contains("Technical") &&
            packs.Series(4).Contains("Shoegazer"), "key-specific series on an empty library");
        Check(packs.Missing("10th", 7, "Jinjin Regular").Single().SetId == 930218 &&
            packs.Missing("Stellium", 7, "Jinjin LN").Single().SetId == 1061136 &&
            packs.Missing("Stellium", 7, "").Count(p => p.SetId == 1061136) == 1, "search ranks and shared sets");
        Check(packs.Missing("", 4, "Celestial").Length == 35 &&
            packs.Series(0).All(name => packs.Missing("", 0, name).Length <= DownloadQueue.Capacity),
            "one click can enqueue any single series");

        foreach (var pack in DanPacks.All)
        foreach (var map in pack.Maps)
        {
            var chart = new ChartMetadata(ChartFormat.OsuMania, "Translated", "Various Artists", "Fixture",
                map.Version, pack.Keys, 100, 0, 120, 480000, "sample.wav", null, BeatmapId: map.Id, BeatmapSetId: pack.SetId);
            var course = DanRuleBook.Identify(chart, JudgeStyle.OsuStable);
            Check(course.Series == (map.Series ?? pack.Series), $"series mismatch {pack.SetId}/{map.Id}: {course.Series}");
            Check(DanPacks.Match(chart with { BeatmapSetId = null }) == pack &&
                DanPacks.Match(chart with { Format = ChartFormat.Quaver }) == null &&
                DanPacks.Match(chart with { Keys = 5 }) == null, "Use osu! identities only for matching layouts");
            if (course.Rules.Family == DanFamily.Celestial)
                Check(course.Rules.Required == pack.Maps.Count, $"Celestial placeholders excluded for {pack.Ranks}");
        }

        DanRules Rules(int set)
        {
            var pack = DanPacks.Find(set)!;
            return DanRuleBook.Identify(new(ChartFormat.OsuMania, pack.Title, "osu!mania 7K Dan Course", "Test",
                pack.Maps[0].Version, pack.Keys, 200, 0, 120, 60000, "a.wav", null, BeatmapSetId: set),
                JudgeStyle.OsuLazer).Rules;
        }
        Check(Rules(1688705) is { Target: 9650, ScoreV2: true, Pause: DanPause.BetweenSongs } ln &&
            ln.ResolveMods(ManiaModSet.Empty).Contains(ManiaModId.ScoreV2), "xfpsb LN");
        Check(Rules(2606682) is { Target: 9600, Style: JudgeStyle.OsuStable } beginner &&
            beginner.Allows(ManiaModId.Mirror) && !beginner.Allows(ManiaModId.DoubleTime), "DIADIA clear");
        Check(Rules(1250207).Target == 9500 && Rules(1903197).Pause == DanPause.BetweenSongs &&
            Rules(2595658).Pause == DanPause.Never, "7K editions and Regular Advanced");
        Check(Rules(2433186).Target == 9550 && Rules(2433173).Target == 9600, "Axin by edition");
        Check(Rules(1924726).Evaluate(.96) == DanVerdict.Below &&
            Rules(1924726).Evaluate(.96000001) == DanVerdict.Clear, "Technical has a strict threshold");
    }
}
