using System.Text;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Tables;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Tables;
using static Checks;

internal static class BmsCourseChecks
{
    public static async Task Run()
    {
        var directory = new DanDirectory([], JudgeStyle.OsuStable);
        var missing = directory.Bms.Missing("", BmsGradeCatalog.Filter, "");
        Check(missing.Length == 189 && directory.Series(-1).Length == 18 &&
            missing.DistinctBy(g => (g.Course.Series, g.Course.Rank)).Count() == missing.Length &&
            missing.DistinctBy(g => string.Join("/", g.Course.Songs.Select(s => s.Hash))).Count() == missing.Length &&
            missing.All(g => g.BuiltIn && g.Installed == 0 && g.Course.Songs.Length == 4 &&
                g.Course.Songs.All(s => s.Hash.Length == 32 && s.Hash.All(Uri.IsHexDigit) &&
                    s.Sha256.Length == 64 && s.Sha256.All(Uri.IsHexDigit) && s.Title != "" && s.Artist != "")),
            "BMS catalog without installed songs");
        Check(directory.Bms.Missing("", 14, "").Length == 35 &&
            directory.Bms.Missing("genocide2018 发狂1段", 7, "").Single().Course.Songs[0].Title == "SOLROS [MX]" &&
            directory.Bms.Missing("發狂皆傳", 14, "").Single().Course.Rank == "皆伝" &&
            directory.Bms.Missing("发狂入门", -1, "").Single().Course.Rank == "入門" &&
            directory.Bms.Missing("第2通常2018 五段", 7, "").Single().Course.Songs[0].Title == "Spectacles Bridge" &&
            directory.Bms.Missing("DPsl1 Prismrose", 14, "").Single().Course.Songs[3].Hash == "d02c8e12c4678a01566f42937444eb79" &&
            directory.Bms.Missing("42a12b5e42b79a86", 7, "").Single().Course.Rank == "sl0",
            "SP and DP search, rank variants and chart identity");
        var sp = directory.Bms.Missing("", -1, "BMS · YOKKO SP").SelectMany(g => g.Course.Songs).ToArray();
        Check(sp.Length == 24 && sp.DistinctBy(s => s.Work).Count() == 12 &&
            sp.All(s => s.Work != "" && s.Sha256.Length == 64 && s.Level > 0 && s.Artist != "") &&
            directory.Bms.Missing("Bathurst", 7, "").Length == 2, "curated BMS works, search and versions");
        var songs = missing.SelectMany(g => g.Course.Songs).DistinctBy(s => s.Hash).ToArray();
        Check(songs.Length == 720 && songs.Count(s => s.Difference) == 328 && songs.Count(s => s.Manual) == 15 &&
            songs.All(s => s.Work != "" || s.Festival > 0 || s.WorkUrl != "") &&
            songs.All(s => s.ManualOnly || s.Work != "" || s.Festival > 0), "chart identity and source availability");
        Check(songs.Count(s => s.Festival > 0) == 350 && songs.All(s => (s.Festival > 0) == (s.Entry > 0)),
            "curated event entries");
        static bool Link(string link) => link == "" || Uri.TryCreate(link, UriKind.Absolute, out var url)
            && url is { Scheme: "http" or "https", UserInfo.Length: 0, IsDefaultPort: true };
        Check(songs.Count(s => s.SabunUrl != "") == 321 && songs.Count(s => s.WorkUrl != "") == 302 &&
            songs.All(s => (s.Difference || s.SabunUrl == "") && Link(s.SabunUrl) && Link(s.WorkUrl)),
            "copy-only links for original works and sabun");
        Gauge();
        await Tables();
        Console.WriteLine("BMS catalog, table round trip, gauge, pause and final verdict passed.");
    }

    private static void Gauge()
    {
        var rules = new DanRules(DanFamily.Bms, 0, JudgeStyle.Bms7, DanPause.Never);
        var chart = new PlayChart(7, [new(0, 1000, 1000), new(1, 1500, 1500)]);
        DanAttempt Start(BmsCourseRun run) => new(new("Test", rules, ManiaModSet.Empty,
            [new(0, 1500, 2, 0, default, "Song")], Track: run.Stage, Run: run));
        Judgement Play(double gauge)
        {
            var judge = new Judgement(chart, profile: rules.Profile, bmsGauge: gauge);
            judge.Apply(new(1000, 0, true));
            judge.Apply(new(1010, 0, false));
            judge.Advance(3000);
            return judge;
        }
        var run = new BmsCourseRun(2, 1, []);
        var first = Start(run);
        var result = Play(1);
        var next = run.Advance(first, result)!;
        Check(!first.Passed(result) && rules.Evaluate(1) == DanVerdict.Incomplete &&
            next.Stage == 2 && Math.Abs(next.Gauge - .97) < 1e-8 && next.Completed[0].Result.Mistakes == 1,
            "carry gauge without granting early clear");
        var final = Start(next);
        var finished = Play(next.Gauge);
        Check(final.Passed(finished) && next.Advance(final, finished) == null &&
            Math.Abs(finished.Health.Value - .941) < 1e-8, "only the surviving finale clears");
        first.Pause(1300);
        Check(run.Advance(first, result) == null && first.Verdict(result) == DanVerdict.Paused, "no carry after pause");
        Check(Math.Abs(Play(.2).Health.Value - .183) < 1e-8 && final.Verdict(Play(.01)) == DanVerdict.Failed,
            "below 30 percent and zero gauge");
    }

    private static async Task Tables()
    {
        string md5 = new('a', 32), sha = new('b', 64);
        string header = $$$"""
            {"name":"My SP","data_url":"local.json","course":[[
             {"name":"I","constraint":["grade"],"md5":["{{{md5}}}","{{{sha}}}"]},
             {"name":"Broken","md5":["{{{md5}}}","bad","{{{sha}}}"]},
             {"name":"Unsupported","constraint":["no_good"],"md5":["{{{md5}}}","{{{sha}}}"]}
            ]]}
            """;
        var bmt = BmsTableReader.Read(Encoding.UTF8.GetBytes($$$"""
            {"name":"Solo","course":[{"name":"II","song":[{"md5":"{{{md5}}}"},{"sha256":"{{{sha}}}"}]}]}
            """), "BMS", default);
        Check(bmt.Courses.Single().Songs.Length == 2 && bmt.Folders.Single().Songs.Length == 2,
            "course-only table is also browsable");
        var dp = BmsTableReader.Read(Encoding.UTF8.GetBytes($$$"""
            {"course":[[{"name":"DP","keys":14,"charts":[{"title":"First","subtitle":"[DP]","sha256":"{{{sha}}}",
             "workUrl":"https://example.com/"},{"md5":"{{{md5}}}"}]}]]}
            """), "Local", default);
        Check(dp.Courses.Single() is { Keys: 14, Songs: [{Title: "First [DP]", WorkUrl: ""}, _] },
            "DP charts array, subtitle and no external source from a local table");
        var temp = Directory.CreateTempSubdirectory("neko-bms-table-");
        try
        {
            string path = Path.Combine(temp.FullName, "header.json");
            File.WriteAllText(path, header);
            File.WriteAllText(Path.Combine(temp.FullName, "local.json"), $$$"""
                [{"md5":"{{{md5}}}","title":"First","artist":"Me"},{"sha256":"{{{sha}}}","title":"Last"}]
                """);
            var store = new TableStore(temp.FullName, (_, _) => throw new Exception("No remote fetch"));
            var cache = new DanDirectoryCache();
            YokkoNeko.Library.IndexedChart[] empty = [];
            Task<DanDirectory> Open() => cache.OpenAsync(empty, JudgeStyle.OsuStable, false, default, temp.FullName);
            var before = await Open();
            await store.Open(0, path, false, empty, default);
            var after = await Open();
            var course = after.Bms.Missing("", -1, "BMS · My SP").Single().Course;
            Check(before != after && after == await Open() && !course.Mirror && course.Rank == "I" &&
                course.Songs is [{ Title: "First", Artist: "Me" }, { Title: "Last" }] && course.Songs[1].Hash == sha,
                "table cache refresh, title lookup, invalid course rejection and constraint preservation");
        }
        finally { temp.Delete(true); }
    }
}
