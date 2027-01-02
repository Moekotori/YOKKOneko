using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;

internal static class ScoreRemovalChecks
{
    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    public static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("yokko-remove-");
        try { await CheckStore(folder.FullName); }
        finally { folder.Delete(true); }
    }

    private static async Task CheckStore(string root)
    {
        var chart = new IndexedChart(ChartSource.Local, new("test.osu"), new string('A', 64),
            new(ChartFormat.OsuMania, "One", "", "", "Normal", 4, 2, 0, 120, 1500, "silent.wav", null),
            new("silent.wav"), null, null, 1, 0, new string('B', 32));
        string key = SongHistory.Identity(chart);
        string log = Path.Combine(root, "scores.jsonl");
        var history = new SongHistory(root);
        var first = new LocalScore(key, 980000, .98, 50, 10, "");
        var second = first with { };
        history.Record(first);
        history.Record(first with { Chart = "other" });
        history.Record(second);
        await history.FlushAsync();
        File.AppendAllText(log, "{torn");
        Check(await history.RemoveRecordAsync(chart, second, null) && ReferenceEquals(history.For(key).Single(), first),
            "Delete one identical play by insertion position");
        Check(!await history.RemoveRecordAsync(chart, second, null) && File.ReadAllText(log).Contains("{torn"),
            "Stale removal is ignored and unrelated data preserved");
        using (File.Open(log, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(!await history.RemoveRecordAsync(chart, first, null) && history.For(key).Count == 1,
                "A failed write cannot remove the in-memory score");

        string id = new ReplayStore(root).Save(key, ChartFormat.OsuMania, 4, 0, JudgementProfile.Default,
            ManiaModSet.Empty, [new(100, 0, true), new(200, 0, false)]);
        var linked = first with { ReplayId = id, Score = 990000 };
        history.Record(linked);
        Check(await history.RemoveRecordAsync(chart, linked, null), "Delete after queued append");
        history = new SongHistory(root);
        Check(history.For(key).Single().Score == first.Score && history.For("other").Count == 1, "Reload exact scores");
        Check(await history.RemoveRecordAsync(chart, history.For(key).Single(), null), "Delete last score");
        var archive = await new ReplayLibrary(root).RefreshAsync([chart], [], [], false, false, null, default);
        history = new SongHistory(root);
        var rows = archive.Shelf.Recordings(0)!;
        Check(rows.Count == 1 && rows.Page(history.For(key), false, 0, 8, removed: history.RemovedRecordings(chart)).Total == 0,
            "A rescan keeps the linked replay file without resurrecting the deleted record");
        string file = Path.Combine(root, "imported-replays", "example.mr");
        history.ToggleRaceReplay(chart, file);
        Check(await history.RemoveRecordAsync(chart, null, file), "Remove imported rival");
        history = new SongHistory(root);
        Check(history.RaceReplay(chart) == null && history.RemovedRecordings(chart)!.Contains("example.mr"),
            "Rival removal persists");
        Console.WriteLine("Personal record removal checks passed");
    }
}
