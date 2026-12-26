using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class StarChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Stars: " + label);
    }

    public static async Task Run()
    {
        // Reference values from sunnyxxy/Star-Rating-Rebirth b6c1d89, algorithm.calculate.
        var dt = new ManiaModSet([ManiaModId.DoubleTime]);
        var ht = new ManiaModSet([ManiaModId.HalfTime]);
        var nm = ManiaModSet.Empty;
        await using var audio = new AudioSession(new Clock());
        foreach (int keys in new[] { 4, 7 })
        {
            List<Note> notes = [];
            for (int i = 0; i < 240; i++)
            {
                int time = 530 + i * 91 + i % 5 * 4, lane = i * 3 % keys;
                notes.Add(new(lane, time, time + (i % 5 == 0 ? 153 : 0)));
                if (i % 8 == 0) notes.Add(new((lane + 1) % keys, time, time));
            }
            var chart = new PlayChart(keys, notes, overallDifficulty: 8.1, allowStacks: true);
            double[] expected = keys == 4 ? [3.94, 5.48, 3.02] : [3.38, 4.74, 2.73];
            foreach (var (mods, stars) in new[] { nm, dt, ht }.Zip(expected))
            {
                var result = ChartDifficulty.Calculate(chart, mods);
                Check(result.Algorithm == StarAlgorithm.Sunny && result.Stars == stars, $"{keys}K {stars} vs {result.Stars}");
                var preview = PreviewAnalysis.Build(chart, mods, 0, null, default);
                var round = new PlaySession(chart, audio, new("test", 0, "", 48000, 0), mods);
                Check(result == preview.Difficulty && result == round.Difficulty, "preview and round mismatch");
            }
            var holdOff = new ManiaModSet([ManiaModId.HoldOff]);
            var playback = new PlayReplay(YokkoNeko.Core.ChartFormat.OsuMania, "demo", "", keys,
                JudgementProfile.Default, dt, [], local: true);
            var watched = new PlaySession(chart, audio, new("test", 0, "", 48000, 0), replay: playback,
                preparedDifficulty: ChartDifficulty.Calculate(chart, nm));
            Check(watched.Difficulty.Stars == expected[1], "replay ignores live cached rating");
            var transformed = PreviewAnalysis.Build(chart, holdOff, 0, null, default);
            Check(transformed.Difficulty.Holds == 0 && transformed.Difficulty.Stars != expected[0], "HO applied before rating");
            var legacy = new PlaySession(chart, audio, new("test", 0, "", 48000, 0),
                plan: new() { Stars = StarAlgorithm.Neko });
            Check(legacy.Difficulty.Algorithm == StarAlgorithm.Neko && legacy.Difficulty.Stars != expected[0], "Neko option");
            var ramp = ChartDifficulty.Calculate(chart, new([ManiaModId.WindUp]));
            Check(ramp.Algorithm == StarAlgorithm.Sunny && ramp.Stars > 0, "dynamic rate");
        }

        var shortChart = new PlayChart(4, [new(0, -100, 0), new(2, 20, 20)]);
        Check(double.IsFinite(ChartDifficulty.Calculate(shortChart, nm).Stars), "short pre-roll");
        var dp = new PlayChart(14, [new(13, 0, 0)], bms: new(14, false));
        Check(ChartDifficulty.Calculate(dp, nm).Algorithm == StarAlgorithm.Neko, "label 14K fallback");
        var folder = Directory.CreateTempSubdirectory("neko-stars-");
        try
        {
            var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
            var index = new SongIndex(await ChartScanner.ScanAsync(path), rootName: "Originals");
            var history = new SongHistory(folder.FullName);
            var cache = new StarCache(folder.FullName);
            var ratings = new SongStars(index, cache, StarAlgorithm.Sunny, nm, false);
            var query = new RatedSongQuery(index, ratings);
            var four = query.Run("blue key=4 sr=0.67", 0, SongShelf.All, SongOrder.Title, history, -1, 0, default);
            int id = four.Groups.Single().Charts.Single();
            Check(ratings.Get(id)?.Difficulty.Stars == .67 && index.Charts[id].Metadata.Osu?.StarRating == null,
                "local rating independent of source");
            Check(index.Groups.SelectMany(g => g.Charts).Where(i => i != id).All(ratings.Pending), "filter before scoring");
            var packs = query.Run("originals stars>0.84", 0, SongShelf.Packs, 0, history, -1, 0, default);
            Check(packs.Packs is [{ Four: 0, Seven: 1 }], "pack search");
            var sorted = query.Run("", 0, SongShelf.All, SongOrder.Difficulty, history, -1, 0, default);
            Check(sorted.Groups.SelectMany(g => g.Charts).Select(i => ratings.Get(i)!.Difficulty.Stars)
                .SequenceEqual([.61, .82, .67, .88]), "level and set ordering");
            var modded = new SongStars(index, cache, StarAlgorithm.Sunny, dt, false);
            modded.Resolve(id, default);
            Check(modded.Get(id)?.Difficulty.Stars == .87, "DT isolated from NM cache");
            var restored = new SongStars(index, new StarCache(folder.FullName), StarAlgorithm.Sunny, nm, false);
            restored.Resolve(id, default, shortChart);
            Check(restored.Get(id) == ratings.Get(id), "persistent cache");
            var neko = new SongStars(index, cache, StarAlgorithm.Neko, nm, false);
            neko.Resolve(id, default);
            Check(neko.Get(id)?.Difficulty.Algorithm == StarAlgorithm.Neko, "algorithm cache separation");
            try { neko.Resolve(id, new(true)); throw new Exception("cancellation ignored"); }
            catch (OperationCanceledException) { }
            history.Record(new("legacy", 1, 1, 1, 1, "") { Keys = 4, Difficulty = 8 });
            history.Record(new("new", 1, 1, 1, 2, "") { Keys = 4, Difficulty = 2, StarSystem = StarAlgorithm.Sunny });
            await history.FlushAsync();
            var rows = new SongHistory(folder.FullName).All;
            Check(PlayerStats.Read(rows).FourTrend is [2] && PlayerStats.Read(rows, StarAlgorithm.Neko).FourTrend is [8],
                "do not mix systems in trends");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("Sunny reference values, Mods, fallback, search, cache and history passed");
    }
}
