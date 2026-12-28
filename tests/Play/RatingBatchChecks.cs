using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Windows.Difficulty;

internal static class RatingBatchChecks
{
    private sealed class Pages : IProgress<SongPage>
    {
        public List<SongPage> Items { get; } = [];
        public void Report(SongPage page) => Items.Add(page);
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Rating batch: " + name);
    }

    public static async Task Run(IndexedChart four, IndexedChart seven, string path, bool native)
    {
        // The SM files are verified by SHA-256. Give each copy its own cache identity.
        const int count = 131;
        var index = new SongIndex(Enumerable.Range(0, count).Select(i => new BeatmapSet(i.ToString(),
            [(i % 2 == 0 ? four : seven) with { OsuMd5 = i.ToString("X32") }])));
        var history = new SongHistory(path);
        SongStars Stars(MsdCalculator calc) =>
            new(index, new StarCache(path), StarAlgorithm.Etterna, ManiaModSet.Empty, false, calc);
        SongPage RunQuery(SongStars stars, CancellationToken token, Pages? pages = null) =>
            new RatedSongQuery(index, stars).Run("sr>0", 0, 0, SongOrder.Title, history, -1, 0, token, pages);

        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        int workers = OperatingSystem.IsWindows() ? Math.Clamp(Environment.ProcessorCount / 2, 1, 4) : 1;
        using var busy = new CountdownEvent(workers);
        const int completed = 6;
        int entered = 0;
        float[] Rate(PatternRows rows, CancellationToken token) => native
            ? MinaCalc.TryRate(rows, token) ?? throw new Exception("No native MSD")
            : [rows.Keys, 1, 2, 3, 4, 5, 6, 7];
        var blocked = Stars((rows, token) =>
        {
            if (token == cancel.Token && Interlocked.Increment(ref entered) > completed)
            {
                busy.Signal();
                token.WaitHandle.WaitOne();
                token.ThrowIfCancellationRequested();
            }
            return Rate(rows, token);
        });
        var query = Task.Run(() => RunQuery(blocked, cancel.Token));
        try
        {
            Check(busy.Wait(1500), "parallel workers did not enter");
            blocked.Prepare(count - 1, default);
            Check(!cancel.IsCancellationRequested && blocked.Get(count - 1) != null, "foreground was blocked");
        }
        finally
        {
            cancel.Cancel();
            try { await query; throw new Exception("Cancelled batch returned a page"); }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        }
        Check(entered == completed + workers && Enumerable.Range(0, count).Count(blocked.Pending) == count - completed - 1,
            "cancelled work published or kept running");

        var pages = new Pages();
        var ratings = Stars(Rate);
        var page = RunQuery(ratings, default, pages);
        Check(pages.Items[0] is { Done: 0, Total: count - completed - 1, Groups.Length: completed + 1 },
            "completed rows from a cancelled batch restored before cold work");
        Check(page.Groups.Select(g => g.Id).SequenceEqual(Enumerable.Range(0, count)), "stable ordering");
        var a = ratings.Get(0)!.Msd!;
        var b = ratings.Get(1)!.Msd!;
        var restored = Stars((_, _) => throw new Exception("Lost a buffered cache entry"));
        Check(RunQuery(restored, default).Groups.Length == count, "reload count");
        for (int i = 0; i < count; i++)
            Check(restored.Get(i)!.Msd!.SequenceEqual(i % 2 == 0 ? a : b), "mixed native results");
        Console.WriteLine($"Rating batch: {workers} workers, foreground preparation, cancellation and cache reload passed");
    }
}
