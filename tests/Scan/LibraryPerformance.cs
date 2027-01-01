using System.Diagnostics;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

// Opt-in microbenchmark. Only the isolated profile is writable, never the supplied library.
internal static class LibraryPerformance
{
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
            Measure("star sort", "", 0, SongOrder.Difficulty, rated);
            Measure("sorted range", "stars>=3 stars<=6", 4, SongOrder.Difficulty, rated);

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
