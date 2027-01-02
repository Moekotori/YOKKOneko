using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class StarChecks
{
    private sealed class Batches : IProgress<SongPage>
    {
        public List<SongPage> Pages { get; } = [];
        public void Report(SongPage value) => Pages.Add(value);
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Stars: " + label);
    }

    public static async Task Run()
    {
        CheckAnalysisRead();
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
            Check(legacy.Difficulty == ChartDifficulty.Calculate(chart, nm, algorithm: StarAlgorithm.Osu),
                "retired option uses osu!mania");
            var ramp = ChartDifficulty.Calculate(chart, new([ManiaModId.WindUp]));
            Check(ramp.Algorithm == StarAlgorithm.Sunny && ramp.Stars > 0, "dynamic rate");
        }

        var shortChart = new PlayChart(4, [new(0, -100, 0), new(2, 20, 20)]);
        Check(double.IsFinite(ChartDifficulty.Calculate(shortChart, nm).Stars), "short pre-roll");
        var dp = new PlayChart(14, [new(13, 0, 0), new(0, 150, 150)], bms: new(14, false));
        var fallback = ChartDifficulty.Calculate(dp, nm);
        Check(fallback is { Algorithm: StarAlgorithm.Osu, Stars: > 0 } &&
            fallback == ChartDifficulty.Calculate(dp, nm, algorithm: StarAlgorithm.Osu), "14K Sunny fallback");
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
                .SequenceEqual([.61, .67, .82, .88]) && sorted.Groups.All(g => g.Charts.Length == 1), "global difficulty order");
            IndexedChart Sample(int keys, double bpm, long date)
            {
                var chart = index.Charts.First(c => c.Metadata.PlayKeys == keys);
                var osu = chart.Metadata.Osu! with { SubmittedUtcTicks = date, RankedUtcTicks = date, AddedUtcTicks = date };
                return chart with { Metadata = chart.Metadata with { CommonBpm = bpm, PlayableLengthMs = bpm * 1000, Osu = osu } };
            }
            var aggregate = new SongIndex(new BeatmapSet[]
            {
                new("variable", [Sample(4, 90, 100), Sample(7, 200, 100)]),
                new("constant", [Sample(4, 140, 200)])
            });
            foreach (var order in new[] { SongOrder.Bpm, SongOrder.Length, SongOrder.Added, SongOrder.Ranked, SongOrder.Submitted })
                Check(aggregate.Query("", 4, SongShelf.All, order, history)[0].Key == "constant", $"set sort {order}");
            var played = query.Run("", 0, SongShelf.All, SongOrder.LastPlayed, history, -1, 0, default);
            var last = played.Groups.Last();
            history.Record(new(SongHistory.Identity(index.Charts[last.Charts[^1]]), 900000, .9, 90, 123, ""));
            Check(query.Run("", 0, SongShelf.All, SongOrder.LastPlayed, history, -1, 0, default)
                .Groups[0].Id == last.Id, "last play follows any difficulty, bypasses cached lists");
            Check(query.Run("", 0, SongShelf.All, SongOrder.LastPlayed, history, -1, PackKind.LastPlayed, default)
                is { Standalone: true, Groups.Length: 4 }, "separate last-played rows");
            var mania = new SongStars(index, cache, StarAlgorithm.Osu, nm, false);
            mania.Resolve(id, default);
            Check(mania.Get(id)?.Difficulty is { Algorithm: StarAlgorithm.Osu, Stars: > 0 }, "mania strain");
            Check(query.Run("title=\"Blue Signal\" played=no sr=0.67", 0, 0, 0, history, -1, 0, default)
                .Groups.Single().Charts.Single() == id, "quoted search with star comparison");
            var row = index.Charts[id];
            CheckLiveRange(row, history, cache, dt);
            var qua = row with { Metadata = row.Metadata with { Format = YokkoNeko.Core.ChartFormat.Quaver, Osu = null } };
            var mineIndex = new SongIndex([new BeatmapSet("mines", [qua])]);
            var mineRatings = new SongStars(mineIndex, cache, StarAlgorithm.Osu, nm, false);
            Check(mineRatings.HasMines(0) == null && ratings.HasMines(id) == false, "mine availability before parsing");
            var mineChart = YokkoNeko.Import.ChartReader.ReadPlayable(
                "Mode: Keys4\nHitObjects:\n- {Lane: 1, StartTime: 200}\n- {Lane: 2, StartTime: 300, Type: Mine}"u8, ".qua");
            mineRatings.Resolve(0, default, mineChart);
            var mineCache = new SongStars(mineIndex, new StarCache(folder.FullName), StarAlgorithm.Osu, nm, false);
            mineCache.Resolve(0, default, shortChart);
            Check(mineRatings.HasMines(0) == true && mineCache.HasMines(0) == true, "mine presence survives cached lookup");
            var plain = new SongStars(mineIndex, cache, StarAlgorithm.Osu, dt, false);
            plain.Resolve(0, default, shortChart);
            Check(plain.HasMines(0) == false, "a Quaver difficulty without mines cannot enable the switch");
            Check(history.EditCollection("", "practice", row), "new local collection");
            await history.FlushAsync();
            var reload = new SongHistory(folder.FullName);
            Check(reload.Contains("practice", row), "persist difficulty");
            var local = query.Run("practice", 0, SongShelf.Packs, 0, reload, -1, PackKind.Collection, default);
            Check(local.Packs.Single().Songs.Single().Charts.Single() == id, "collection preserves difficulty");
            Check(reload.EditCollection("practice", "new", row) && reload.EditCollection("new", "new", row)
                && !reload.Contains("new", row) && reload.EditCollection("new", "", row), "rename, remove and delete");
            await reload.FlushAsync();
            Check(query.Run("", 0, SongShelf.Packs, 0, history, -1, PackKind.Artist, default).Packs
                .Sum(p => p.Four + p.Seven) == 4, "group by artist");
            var all = index.GroupOf(id);
            Check(index.Charts[all.Charts[ratings.Recommend(all, 7, .67)]].Metadata.PlayKeys == 7,
                "recommendation keeps key count");
            var modded = new SongStars(index, cache, StarAlgorithm.Sunny, dt, false);
            modded.Resolve(id, default);
            Check(modded.Get(id)?.Difficulty.Stars == .87, "DT isolated from NM cache");
            CheckAlgorithmSwitch(index, history, modded, dt, id);
            var old = new
            {
                Key = $"Sunny-{row.Metadata.Format}-{row.Metadata.Bms(false).Automatic}-{SongHistory.Identity(row)}",
                Value = new SongRating(new(6.67, 0, 0, 0, 0, 0) { Algorithm = StarAlgorithm.Neko }, 100)
            };
            File.AppendAllText(Path.Combine(folder.FullName, "stars-v2.jsonl"), "\n" + System.Text.Json.JsonSerializer.Serialize(old));
            var restored = new SongStars(index, new StarCache(folder.FullName), StarAlgorithm.Sunny, nm, false);
            restored.Resolve(id, default, shortChart);
            Check(restored.Get(id) == ratings.Get(id), "keep cached Sunny, ignore retired fallback");
            await StarCacheChecks.Verify(folder.CreateSubdirectory("blocks").FullName, index, id, old.Key, shortChart);
            try { restored.Resolve(id, new(true)); throw new Exception("cancellation ignored"); }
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

    private static void CheckAnalysisRead()
    {
        ReadOnlySpan<byte> source = """
            osu file format v14
            [General]
            Mode:3
            [Difficulty]
            CircleSize:4
            OverallDifficulty:7
            [TimingPoints]
            0,500,4,2,1,100,1,0
            1200,-50,4,2,1,100,0,0
            [HitObjects]
            448,192,1000,1,0,0:0:0:0:tap.wav
            64,192,1000,128,0,1400:0:0:0:0:
            192,192,1300,1,0,0:0:0:0:
            320,192,1900,1,0,0:0:0:0:
            """u8;
        var quick = YokkoNeko.Import.ChartReader.ReadPlayable(source, ".osu", 0, analysisOnly: true, expectedNotes: 1);
        var full = YokkoNeko.Import.ChartReader.ReadPlayable(source, ".osu", 0);
        Check(quick.Samples.Files.Length == 0 && full.Samples.Files.Contains("tap.wav") &&
            quick.Count == 4 && quick.ScrollProfile.HasSv == full.ScrollProfile.HasSv, "isolated analysis read");
        var mods = new ManiaModSet([ManiaModId.DoubleTime]);
        var a = ChartDifficulty.Analyze(quick, mods, algorithm: StarAlgorithm.Osu);
        var b = ChartDifficulty.Analyze(full, mods, algorithm: StarAlgorithm.Osu);
        Check(a.Difficulty == b.Difficulty && a.Rows.Rows.SequenceEqual(b.Rows.Rows) &&
            a.Rows.Rows is [{ Mask: 9 }, { Mask: 2 }, { Mask: 4 }], "analysis preserves chords and timing");
    }

    private static void CheckAlgorithmSwitch(SongIndex index, SongHistory history, SongStars sunny, ManiaModSet dt, int id)
    {
        // DT results cannot be recovered from disk. Switching must retain even a partial batch.
        var mania = sunny.WithOptions(StarAlgorithm.Osu, dt, false);
        Check(mania.Pending(id), "a new algorithm starts with its own ratings");
        mania.Resolve(id, default);
        var msd = mania.WithOptions(StarAlgorithm.Etterna, dt, false);
        var back = msd.WithOptions(StarAlgorithm.Sunny, new([ManiaModId.DoubleTime]), false);
        Check(ReferenceEquals(back.Get(id), sunny.Get(id)), "restore an already rated difficulty immediately");
        var progress = new Batches();
        SongPage Filter(SongStars stars) => new RatedSongQuery(index, stars)
            .Run("sr>=0", 0, 0, SongOrder.Title, history, -1, 0, default, progress);
        Filter(back);
        Check(progress.Pages.First().Total == index.Charts.Length - 1, "resume only missing difficulties");
        progress.Pages.Clear();
        var other = back.WithOptions(StarAlgorithm.Osu, dt, false);
        Check(ReferenceEquals(other.Get(id), mania.Get(id)), "restore osu!mania separately");
        Filter(other.WithOptions(StarAlgorithm.Sunny, dt, false));
        Check(progress.Pages.Count == 0, "no new batch after a complete algorithm switch");
        Check(back.WithOptions(StarAlgorithm.Sunny, dt, true).Pending(id) &&
            back.WithOptions(StarAlgorithm.Sunny, ManiaModSet.Empty, false).Pending(id) &&
            back.WithOptions(StarAlgorithm.Sunny, dt, false, (_, _) => null).Pending(id),
            "layout, Mod or calculator changes isolate projections");
    }

    private static void CheckLiveRange(IndexedChart sample, SongHistory history, StarCache cache, ManiaModSet dt)
    {
        IndexedChart Imported(double value) => sample with
        {
            Metadata = sample.Metadata with { Osu = sample.Metadata.Osu! with { StarRating = value } }
        };
        var index = new SongIndex([
            new BeatmapSet("imported", [Imported(2.39), Imported(2.4), Imported(8.6), Imported(8.61)]),
            new BeatmapSet("local", [sample])
        ]);
        var stars = new SongStars(index, cache, StarAlgorithm.Osu, ManiaModSet.Empty, false);
        var query = new RatedSongQuery(index, stars);
        var batches = new Batches();
        var result = query.Run("sr<=8.6", 4, 0, 0, history, -1, 0, default, batches);
        Check(batches.Pages is [{ Done: 0, Total: 1, Groups: [{ Charts: [0, 1, 2] }] }] &&
            result.Groups is [{ Charts: [0, 1, 2] }, { Charts: [4] }], "publish known stars before reading missing charts");
        Check(stars.Pending(1) && stars.Value(1) == 2.4 && stars.Get(1) == null, "imported stars need no note analysis");
        batches.Pages.Clear();
        result = query.Run("sr>=2.4 sr<=8.6", 4, 0, 0, history, -1, 0, default, batches);
        Check(result.Groups is [{ Charts: [1, 2] }] && batches.Pages.Count == 0, "inclusive range uses ready values");
        Check(stars.WithOptions(StarAlgorithm.Osu, dt, false).Value(1) == null &&
            stars.WithOptions(StarAlgorithm.Sunny, ManiaModSet.Empty, false).Value(1) == null,
            "source stars cannot leak into other Mods or algorithms");
    }
}
