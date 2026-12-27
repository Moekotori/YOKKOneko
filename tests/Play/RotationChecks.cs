using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class RotationChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Song pool: " + message);
    }

    public static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("neko-training-");
        try
        {
            await Search(folder.FullName);
            Select(folder.FullName);
        }
        finally { folder.Delete(true); }
        Console.WriteLine("Pattern queries, rotation reasons, diversity, filters and exhaustion passed");
    }

    private static async Task Search(string path)
    {
        await File.WriteAllBytesAsync(Path.Combine(path, "quiet.wav"), [0]);
        for (int i = 0; i < 2; i++)
        {
            string notes = string.Join(',', Enumerable.Range(0, 16).Select(j =>
                "{\"beat\":[" + j + ",0,1],\"column\":0" + (i == 0 ? ",\"endbeat\":[" + j + ",1,2]" : "") + "}"));
            string json = """{"meta":{"mode":0,"audio":"quiet.wav","mode_ext":{"column":4},"version":"4K","song":{"title":"Test NUM","artist":"Fixture"}},"time":[{"beat":[0,0,1],"bpm":TEMPO}],"note":[NOTES]}""";
            await File.WriteAllTextAsync(Path.Combine(path, i + ".mc"), json.Replace("NUM", i.ToString()).Replace("TEMPO", i == 0 ? "120" : "400").Replace("NOTES", notes));
        }
        var index = new SongIndex(await ChartScanner.ScanAsync(path));
        var stars = new SongStars(index, new StarCache(path), StarAlgorithm.Sunny, ManiaModSet.Empty, false);
        var history = new SongHistory(path);
        var query = new RatedSongQuery(index, stars);
        int[] Find(string text, int keys = 4) => query.Run(text, keys, SongShelf.All, SongOrder.Title,
            history, -1, PackKind.All, default).Groups.SelectMany(g => g.Charts).ToArray();
        var hold = Find("pattern=LN bpm>=110");
        Check(hold.Length == 1 && stars.Overview(hold[0], default).Holds.Count == 16 &&
            Find("键型!=长条").Length == 1 && Find("pattern=LN", 7).Length == 0 && Find("pattern=LN bpm>130").Length == 0,
            "hold search and retained constraints, charts=" + index.Charts.Length + ", matches=" + hold.Length);
        Check(Find("skill:Jack").Length > 0 && Find("pattern=Jack").SequenceEqual(Find("pattern=JackSpeed")),
            "jack aliases");
        string changed = RatedSongQuery.WithPattern("\"Test 0\" pattern=Stream bpm>=110", "LN");
        Check(Find(changed).SequenceEqual(hold) && RatedSongQuery.WithPattern(changed, "") == "\"Test 0\" bpm>=110",
            "replace only the pattern term");
    }

    private static void Select(string path)
    {
        IndexedChart Make(int i) => new(ChartSource.Local, new("track.mc"), i.ToString("X64"),
            new(ChartFormat.Malody, "Title", "Artist", "", "4K", i == 5 ? 7 : 4, 10, 0, 170, 8000, null, null,
                PlayLevel: i < 2 ? "10" : "20"), new("quiet.wav"), null, null, 0, 0);
        var charts = Enumerable.Range(0, 7).Select(Make).ToArray();
        var index = new SongIndex([new BeatmapSet("set", charts)]);
        var stars = new SongStars(index, new StarCache(path), StarAlgorithm.Sunny, ManiaModSet.Empty, false);
        LocalScore Sample(int id, int time) => new(SongHistory.Identity(charts[id]), 900000, .9, 100, time, "")
        {
            Keys = 4, StarSystem = StarAlgorithm.Sunny, Difficulty = id < 2 ? 4 : 2,
            Pattern = id < 2 ? PatternSkill.Stream : PatternSkill.Jack
        };
        var history = Enumerable.Range(0, 16).Select(i => Sample(i % 4, i)).ToArray();
        var group = new SongGroup(0, "set", [0, 1, 2, 4, 5]);
        var pool = new SongRotation(charts, [group], stars, history, false);
        var offered = pool.Offer(0, [0]);
        Check(offered is [{ Index: 1, Reason: "near" }, { Index: 2, Reason: "weak", Focus: "JackSpeed" },
            { Index: 4, Reason: "fresh" }], "roles and exact filter scope " + string.Join(", ", offered.AsEnumerable()));
        Check(pool.Offer(2, [0, 2]).Select(c => c.Index).Order().SequenceEqual([1, 4]) &&
            pool.Offer(4, [0, 2, 4, 1]).Length == 0, "unselected cards remain, no repeats");
        var small = new SongRotation(charts, [group], stars, [], false);
        Check(small.Offer(0, [0]) is [_, _, _] few && few.All(c => c.Reason != "weak"), "no invented weak skill");
    }
}
