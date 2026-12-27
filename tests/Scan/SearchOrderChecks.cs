using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

internal static class SearchOrderChecks
{
    private sealed class CancelOnFirstPage(CancellationTokenSource source) : IProgress<SongPage>
    {
        public SongPage? First { get; private set; }
        public void Report(SongPage page)
        {
            First = page;
            source.Cancel();
        }
    }

    public static void Run(SongHistory history, string directory)
    {
        var sets = LibrarySample.Create(641);
        var pair = sets[0].Difficulties;
        sets[0] = sets[0] with { Difficulties = [
            pair[0] with { File = new(Path.Combine(directory, "missing.osu")) },
            pair[1] with { Metadata = pair[1].Metadata with { Artist = "Zulu" } }
        ] };
        var index = new SongIndex(sets);
        SongGroup[] Artist(string text) => index.Query(text, 0, SongShelf.All, SongOrder.Artist, history);
        var full = Artist("");
        if (!Artist("keys=4 bpm>=150").Select(g => g.Id).SequenceEqual(full.Where(g => g.Id % 160 >= 70).Select(g => g.Id))
            || Artist("keys=7")[^1].Id != 0)
            throw new Exception("Filtered order must use the first remaining difficulty, including artist changes");

        var stars = new SongStars(index, new StarCache(directory), StarAlgorithm.Osu, ManiaModSet.Empty, false);
        var query = new RatedSongQuery(index, stars);
        SongGroup[] Sorted(string text, int keys = 0, CancellationToken token = default) =>
            query.Run(text, keys, SongShelf.All, SongOrder.Difficulty, history, -1, PackKind.All, token).Groups;
        var four = Sorted("", 4);
        var all = Sorted("");
        int[] Ids(IEnumerable<SongGroup> rows) => rows.Select(g => g.Charts.Single()).ToArray();
        var expected = Enumerable.Range(0, index.Charts.Length).OrderBy(id => stars.Value(id))
            .ThenBy(id => index.Charts[id].Metadata.Title, StringComparer.OrdinalIgnoreCase).ToArray();
        if (!Ids(all).SequenceEqual(expected) || !ReferenceEquals(all, Sorted("")) ||
            !Ids(four).SequenceEqual(expected.Where(id => id % 2 == 0)) ||
            !Ids(Sorted("sr>=4 sr<=6")).SequenceEqual(expected.Where(id => stars.Value(id) is >= 4 and <= 6)) ||
            !Ids(Sorted("format=osu!mania sr>=3 bpm>=100", 7)).SequenceEqual(
                expected.Where(id => id % 2 == 1 && stars.Value(id) >= 3 && id / 2 % 160 >= 20)))
            throw new Exception("A full rating order and its filtered subsets must keep the same tie order");
        try { Sorted("", token: new(true)); throw new Exception("Cached rating order ignored cancellation"); }
        catch (OperationCanceledException) { }

        // An excluded imported rating should not trigger a read even for an SV query.
        Sorted("id=1 sr>9 sv=yes");
        if (!stars.Pending(0)) throw new Exception("A known star mismatch caused a chart read");
        stars.Resolve(0, default);
        if (stars.Value(0) != null || Sorted("")[^1].Charts[0] != 0 || Sorted("sr>=0").Length != all.Length - 1)
            throw new Exception("A failed detail read left an imported star in the cached order");

        var cold = stars.WithOptions(StarAlgorithm.Sunny, ManiaModSet.Empty, false);
        using var cancel = new CancellationTokenSource();
        var progress = new CancelOnFirstPage(cancel);
        try
        {
            new RatedSongQuery(index, cold).Run("", 0, SongShelf.All, SongOrder.Difficulty, history,
                -1, PackKind.All, cancel.Token, progress);
            throw new Exception("A cold rating sort did not publish a cancellable first page");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        if (progress.First is not { Done: 0, Standalone: true } page || page.Total != index.Charts.Length ||
            page.Groups.Length != page.Total || !Enumerable.Range(0, page.Total).All(cold.Pending))
            throw new Exception("The provisional order must be available before reading charts");
    }
}
