using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

internal static class PatternSearchChecks
{
    private sealed class FirstPage(CancellationTokenSource stop) : IProgress<SongPage>
    {
        public void Report(SongPage page)
        {
            Check(page is { Done: 0, Total: 199, Groups.Length: 1 }, "cached rows visible before cold reads");
            stop.Cancel();
        }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Pattern search: " + message);
    }

    public static void Run(string directory)
    {
        var sets = LibrarySample.Create(100);
        var sample = sets[0].Difficulties[0];
        sets[0] = sets[0] with { Difficulties = [
            sample with { Metadata = sample.Metadata with { Title = "Stream" } }, sets[0].Difficulties[1]
        ] };
        var index = new SongIndex(sets);
        var history = new SongHistory(directory);
        var cache = new StarCache(directory, persistMinaPatterns: true);
        SongStars Create(StarCache store) => new(index, store, StarAlgorithm.Osu, ManiaModSet.Empty, false,
            (_, _) => throw new Exception("Unexpected calculation"));
        var stars = Create(cache);
        var query = new RatedSongQuery(index, stars);
        SongGroup[] Find(string text, int keys = 0) =>
            query.Run(text, keys, SongShelf.All, SongOrder.Title, history, -1, PackKind.All, default).Groups;
        int[] Ids(string text) => Find(text).SelectMany(x => x.Charts).ToArray();
        var pair = new ChartPattern(PatternSkill.Jack, PatternSkill.Stream, .6, new float[8]);
        stars.Tags.Remember(1, pair);
        using var stop = new CancellationTokenSource();
        try
        {
            query.Run("stream", 0, SongShelf.All, SongOrder.Title, history, -1, PackKind.All, stop.Token,
                new FirstPage(stop));
            throw new Exception("Cancelled search completed");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        Check(stars.Tags.Pending(0), "no background reads after cancellation");
        for (int i = 0; i < index.Charts.Length; i++)
            if (i != 1) stars.Tags.Remember(i, new(i == 2 ? PatternSkill.Stream : PatternSkill.Jumpstream,
                PatternSkill.None, 0, new float[8]));
        Check(Ids("StReAm").SequenceEqual([1, 2]) && Ids("stream keys=7").SequenceEqual([1]) &&
            Ids("stream bpm>=81").SequenceEqual([2]), "main and secondary, exact token and metadata intersection");
        Check(Ids("jack stream").SequenceEqual([1]) && Ids("LN").SequenceEqual([1]) &&
            Ids("js").SequenceEqual(Ids("Chordstream")), "aliases, multiple labels and LN");
        Check(Ids("\"stream\"").SequenceEqual([0]) && Ids("str").SequenceEqual([0]) &&
            Ids("title=stream").SequenceEqual([0]) &&
            RatedSongQuery.ClearFlags("\"stream\" sv=yes") == "\"stream\"" &&
            RatedSongQuery.WithPattern("stream 7k", "Jack") == "pattern=Jack 7k", "literal words and filter edits");
        Check(ReferenceEquals(Find("stream"), Find("pattern=Stream")), "reuse equivalent queries");
        cache.Patterns!.Save(index.Charts, stars.Tags, false, default);
        stars.Tags.Remember(2, pair with { Secondary = PatternSkill.None });
        Check(Ids("stream").SequenceEqual([1]), "changed classification invalidates cached rows");
        stars = Create(new(directory, persistMinaPatterns: true));
        query = new(index, stars);
        Check(Ids("stream").SequenceEqual([1, 2]) && stars.Labels(1) == (PatternSkill.Jack, PatternSkill.Stream) &&
            Ids("ln").SequenceEqual([1]), "restart restores labels, order and hold flag without source files");
        Check(stars.WithOptions(StarAlgorithm.Osu, new([ManiaModId.DoubleTime]), false).Tags.Pending(1),
            "no stale labels when switching speed");
        Console.WriteLine("Pattern keywords, partial results, restart, cancellation and cache invalidation passed");
    }
}
