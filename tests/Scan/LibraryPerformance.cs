using System.Diagnostics;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

// Opt-in microbenchmark. Only the isolated profile is writable, never the supplied library.
internal static class LibraryPerformance
{
    private sealed class FirstPage(CancellationTokenSource stop) : IProgress<SongPage>
    {
        public int Pending { get; private set; }
        public void Report(SongPage page)
        {
            Pending = page.Total;
            stop.Cancel();
        }
    }

    public static async Task First(string path)
    {
        var profile = Directory.CreateTempSubdirectory("neko-first-");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            var state = LibrarySources.Read(profile.FullName).Select(path);
            var progress = new LibraryProgress();
            var timer = Stopwatch.StartNew();
            var library = await MountedSongs.OpenAsync(profile.FullName, state, "", timeout.Token,
                mode: LibraryOpenMode.Browse, progress: progress);
            using (library)
            {
                var view = library.Read(null, timeout.Token);
                Console.WriteLine($"first list {timer.Elapsed.TotalMilliseconds:F1} ms, " +
                    $"{view.Songs.Charts.Length} playable, {view.Songs.Groups.Length} songs, " +
                    $"partial={library.ShowingBatch}, examined={progress.Examined}");
                if (view.Songs.Charts.Length == 0) throw new InvalidOperationException(view.Warning);
                if (library.ShowingBatch && Directory.Exists(Path.Combine(profile.FullName, "index")))
                    throw new InvalidOperationException("A partial scan was persisted");
            }
            await library.Validation.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            Console.WriteLine("First-list timeout");
            Environment.ExitCode = 2;
        }
        finally { profile.Delete(true); }
    }

    public static async Task Run(string? path)
    {
        var profile = Directory.CreateTempSubdirectory("neko-perf-");
        try
        {
            if (path != null)
            {
                var state = LibrarySources.Read(profile.FullName).Select(path);
                for (int i = 0; i < 2; i++)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    try { await MeasureOpen(i, timeout.Token); }
                    catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                    {
                        Console.WriteLine($"Open #{i + 1} did not finish within 10 seconds.");
                        Environment.ExitCode = 2;
                        return;
                    }
                }
                return;

                async Task MeasureOpen(int i, CancellationToken token)
                {
                    var timer = Stopwatch.StartNew();
                    using var mount = await MountedSongs.OpenAsync(profile.FullName, state, "", token,
                        mode: LibraryOpenMode.Browse);
                    var result = mount.Read(state.Focus, token);
                    if (mount.ShowingBatch)
                    {
                        Console.WriteLine($"first batch: {timer.Elapsed.TotalMilliseconds:F1} ms, " +
                            $"{result.Songs.Charts.Length} playable, {result.Songs.Groups.Length} songs");
                        string selected = SongHistory.Identity(result.Songs.Charts[^1]);
                        await mount.Validation.WaitAsync(token);
                        while (!mount.PrepareUpdate()) await Task.Delay(1, token);
                        result = mount.Read(selected, token);
                        if (mount.ShowingBatch || result.Focus < 0)
                            throw new Exception("Missing focus after completing the scan");
                    }
                    Console.WriteLine($"open #{i + 1}: {timer.Elapsed.TotalMilliseconds:F1} ms, " +
                        $"{result.Songs.Charts.Length} playable, {result.Songs.Groups.Length} songs, " +
                        $"{result.Songs.Packs.Length} packs, {result.Reused} reused, " +
                        $"{profile.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length):N0} bytes");
                    if (result.Songs.Charts.Length == 0) throw new InvalidOperationException(result.Warning);
                    state = state with { Focus = SongHistory.Identity(result.Songs.Charts[^1]) };
                    if (i != 0 && result.Focus < 0) throw new Exception("Missing focus after reopen");
                    if (i != 0)
                    {
                        await mount.Validation.WaitAsync(token);
                        Console.WriteLine($"including verification: {timer.Elapsed.TotalMilliseconds:F1} ms, " +
                            $"changed={mount.Changed}");
                    }
                }
            }

            var sets = LibrarySample.Create(50_000);
            var history = new SongHistory(profile.FullName);
            long before = GC.GetTotalMemory(true);
            var watch = Stopwatch.StartNew();
            var index = new SongIndex(sets);
            watch.Stop();
            long live = GC.GetTotalMemory(true) - before;
            GC.KeepAlive(sets);
            Console.WriteLine($"index {index.Charts.Length} charts: {watch.Elapsed.TotalMilliseconds:F1} ms, " +
                $"{live / 1048576d:F1} MiB additional managed memory");
            Measure("all", "", 0);
            Measure("4K", "", 4);
            Measure("artist sort", "", 0, SongOrder.Artist);
            Measure("first letter", "m", 0);
            Measure("two letters", "ma", 0);
            Measure("title field", "title=48917", 0);
            Measure("mapper field", "mapper==\"Mapper 81\"", 0);
            Measure("rare", "Signal 48917", 0);
            Measure("common", "hyper", 7);
            Measure("format", "format=osu!mania", 0);
            Measure("key + text", "keys=7 ma", 0);
            Measure("artist + bpm", "bpm>=120", 0, SongOrder.Artist);
            Measure("CJK", "夜空", 0);
            Measure("absent", "zzmissing", 0);
            Measure("by ID", "id=98765", 0);
            Measure("numeric", "key=4 bpm>=150 stars<6 length>=1:30", 0);
            var stars = new SongStars(index, new StarCache(profile.FullName), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            var rated = new RatedSongQuery(index, stars);
            Measure("artist group", "", 0, ratings: rated, group: PackKind.Artist);
            Measure("key group", "bpm>=120", 0, ratings: rated, group: PackKind.Keys);
            Measure("star range", "stars>=4 stars<=7", 0, ratings: rated);
            MeasureDrag(0, SongOrder.Title);
            Measure("star sort", "", 0, SongOrder.Difficulty, rated);
            Measure("sorted range", "stars>=3 stars<=6", 4, SongOrder.Difficulty, rated);
            MeasureDrag(4, SongOrder.Difficulty);
            var cold = new RatedSongQuery(index, stars.WithOptions(StarAlgorithm.Sunny, ManiaModSet.Empty, false));
            for (int i = 0; i < 3; i++)
            {
                // Stop at the first page, before any file reads or actual Sunny calculations.
                using var stop = new CancellationTokenSource();
                var page = new FirstPage(stop);
                string expression = $"sr>={i + 1}";
                long start = GC.GetAllocatedBytesForCurrentThread();
                var stamp = Stopwatch.GetTimestamp();
                try { cold.Run(expression, 4, 0, 0, history, -1, 0, stop.Token, page); }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                double elapsed = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
                if (page.Pending != index.Four) throw new Exception("Incomplete cold rating batch");
                Console.WriteLine($"cold range #{i + 1}: {page.Pending} pending, {elapsed:F3} ms, {allocated:N0} B/query");
            }
            float[] sampleScores = [20, 20, 5, 10, 4, 15, 8, 6];
            for (int id = 0; id < index.Charts.Length; id++)
                stars.Tags.Remember(id, new(id % 3 == 0 ? PatternSkill.Stream : PatternSkill.Jack,
                    id % 5 == 1 ? PatternSkill.Technical : PatternSkill.None, 0, sampleScores));
            Measure("stream", "stream", 0, ratings: rated);
            Measure("secondary", "technical", 0, ratings: rated);
            Measure("combined", "stream bpm>=150", 4, ratings: rated);
            var cache = new StarCache(profile.FullName, persistMinaPatterns: true);
            cache.Patterns!.Save(index.Charts, stars.Tags, false, default);
            var restored = new SongStars(index, cache, StarAlgorithm.Osu, ManiaModSet.Empty, false,
                (_, _) => throw new Exception("Unexpected rating while restoring labels"));
            Measure("restored", "stream", 0, ratings: new(index, restored));
            if (!restored.Tags.Complete) throw new Exception("Incomplete pattern archive");

            void MeasureDrag(int keys, SongOrder order)
            {
                // Move both ends across the sample's seven star buckets. Never repeat a query.
                string[] ranges = Enumerable.Range(0, 9).Select(i =>
                    FormattableString.Invariant($"sr>={2 + i * .4:F1} sr<={5 + i * .4:F1}")).ToArray();
                double[] times = new double[ranges.Length];
                int total = 0;
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < ranges.Length; i++)
                {
                    var stamp = Stopwatch.GetTimestamp();
                    total += rated.Run(ranges[i], keys, SongShelf.All, order, history, -1, PackKind.All, default).Groups.Length;
                    times[i] = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                }
                long allocated = (GC.GetAllocatedBytesForCurrentThread() - start) / ranges.Length;
                Array.Sort(times);
                string mode = keys == 0 ? "all" : $"{keys}K";
                Console.WriteLine($"drag {order} {mode}: {total} rows, median {times[4]:F3} ms, " +
                    $"max {times[^1]:F3} ms, {allocated:N0} B/query");
            }

            void Measure(string name, string text, int keys, SongOrder order = SongOrder.Title,
                RatedSongQuery? ratings = null, PackKind group = PackKind.All)
            {
                int Find()
                {
                    if (ratings == null) return index.Query(text, keys, SongShelf.All, order, history).Length;
                    if (group == PackKind.All)
                        return ratings.Run(text, keys, SongShelf.All, order, history, -1, group, default).Groups.Length;
                    return ratings.Run(text, keys, SongShelf.Packs, order, history, -1, group, default)
                        .Packs.Sum(pack => pack.ChartCount);
                }
                long first = Stopwatch.GetTimestamp();
                int count = Find();
                double initial = Stopwatch.GetElapsedTime(first).TotalMilliseconds;
                double[] times = new double[9];
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int sample = 0; sample < times.Length; sample++)
                {
                    var stamp = Stopwatch.GetTimestamp();
                    if (Find() != count) throw new Exception("Unstable result count");
                    times[sample] = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                }
                long allocated = (GC.GetAllocatedBytesForCurrentThread() - start) / times.Length;
                Array.Sort(times);
                Console.WriteLine($"{name,-12} {count,6}: first {initial,8:F3} ms, median {times[4],8:F3} ms, " +
                    $"max {times[^1],8:F3} ms, {allocated,10:N0} B/query");
            }
        }
        finally { profile.Delete(true); }
    }
}
