using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

static class RivalChecks
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception("Race " + why);
    }

    public static async Task Run()
    {
        var directory = Directory.CreateTempSubdirectory("neko-rivals-");
        try { await CheckBoard(directory.FullName); }
        finally
        {
            var recordings = Path.Combine(directory.FullName, "replays");
            if (Directory.Exists(recordings))
            {
                foreach (var file in Directory.GetFiles(recordings, "*.ynr")) File.Delete(file);
                Directory.Delete(recordings);
            }
            foreach (var name in new[] { "scores.jsonl", "shelves.json", "shelves.json.bak", "shelves.json.lock" }) File.Delete(Path.Combine(directory.FullName, name));
            directory.Delete();
        }
    }

    private static async Task CheckBoard(string directory)
    {
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(1, 1500, 1500)]);
        var profile = JudgementProfile.Default;
        var mods = ManiaModSet.Empty;
        var shelf = new SongHistory(directory);
        var store = new ReplayStore(directory);
        var song = new IndexedChart(ChartSource.Local, new("test.osu"), new string('A', 64),
            new(ChartFormat.OsuMania, "One", "", "", "Normal", 4, 2, 0, 120, 1500, "silent.wav", null),
            new("silent.wav"), null, null, 1, 0, new string('B', 32));
        string key = SongHistory.Identity(song);

        LocalScore Take(int offset, int played, JudgementProfile p)
        {
            PlayInput[] input = [new(1000 + offset, 0, true), new(1150, 0, false), new(1500, 1, true), new(1530, 1, false)];
            var id = store.Save(key, ChartFormat.OsuMania, 4, 0, p, mods, input);
            var replay = store.Open(id, key, ChartFormat.OsuMania, 4).Replay;
            var judged = new ReplayStudy(chart, replay).Evaluate(p, 0);
            return new(key, judged.Score, judged.Result.Accuracy, 2, played, "")
            {
                ReplayId = id, Keys = chart.Keys, Fingerprint = mods.Fingerprint, JudgementFingerprint = judged.Rules.Fingerprint
            };
        }

        var best = Take(0, 1, profile);
        shelf.Record(best);
        var solo = RaceEntries.Select(shelf, song, chart, mods, profile).Load(store, song, chart, mods, profile, default);
        Check(solo.Count == 2 && solo[1].Kind == RivalKind.BestAndLast, "PB and previous coincide");
        var last = Take(100, 3, profile);
        shelf.Record(last);
        var guest = Take(65, 4, JudgementProfile.Preset(JudgeStyle.OsuLazer));
        string path = Path.Combine(directory, "replays", guest.ReplayId + ".ynr");
        shelf.ToggleRaceReplay(song, path);
        await shelf.FlushAsync();
        shelf = new(directory);
        var entries = RaceEntries.Select(shelf, song, chart, mods, profile);
        var direct = ReplayFiles.Open(path, [song], 0, default);
        Check(ReplayStudy.Guest(chart, direct.Replay, mods, profile).Timeline != null, "direct simulation");
        var board = entries.Load(store, song, chart, mods, profile, default);
        Check(entries.Guest == path && board.Count == 4 && board.GuestIssue == RivalIssue.None &&
            board[1].Kind == RivalKind.Best && board[2].Kind == RivalKind.Last &&
            board[3].Timeline.At(2000) == 850000 && guest.Score != 850000,
            "persisted guest is re-scored alongside PB and previous play");
        var rows = new RivalBoard.Standing[4];
        board.Rank(2000, 850000, rows);
        Check(rows[0] is { Slot: 1, Rank: 1 } && rows[1] is { Slot: 0, Rank: 2 } &&
            rows[2] is { Slot: 3, Rank: 2 } && rows[3] is { Slot: 2, Rank: 4 }, "tie handling and player rank");
        board.Rank(900, 0, rows);
        Check(rows.All(r => r.Score == 0 && r.Rank == 1), "retry and seeking");
        var invalid = (entries with { Guest = path + ".ynr" }).Load(store, song, chart, mods, profile, default);
        Check(invalid.GuestIssue == RivalIssue.Unreadable && invalid.Count == 3, "missing guest preserves local competitors");
        var mirror = new ManiaModSet([ManiaModId.Mirror]);
        var alt = store.Open(guest.ReplayId!, key, ChartFormat.OsuMania, 4).Replay;
        Check(ReplayStudy.Guest(chart, alt, mirror, profile) == (null, RivalIssue.Arrangement) &&
            ReplayStudy.Guest(chart, alt, new([ManiaModId.DoubleTime]), profile) == (null, RivalIssue.Rate),
            "distinguish changed lanes and speeds");
        var misses = new PlayChart(4, Enumerable.Range(1, 32).Select(i => new Note(2, i * 300, i * 300)));
        var drained = new RaceEntries(null, null, path).Load(store, song, misses, mods,
            JudgementProfile.Preset(JudgeStyle.OsuLazer), default);
        Check(drained.Count == 1 && drained.GuestIssue == RivalIssue.Health,
            "complete recording loses all health when rejudged");
        shelf.ToggleRaceReplay(song, path);
        await shelf.FlushAsync();
        Check(new SongHistory(directory).RaceReplay(song) == null, "remove rival");
    }
}
