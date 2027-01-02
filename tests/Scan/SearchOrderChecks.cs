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
        CheckRelevance(history, directory);
        var sets = LibrarySample.Create(641);
        var pair = sets[0].Difficulties;
        sets[0] = sets[0] with { Difficulties = [
            pair[0] with { File = new(Path.Combine(directory, "missing.osu")) },
            pair[1] with { Metadata = pair[1].Metadata with { Artist = "Zulu" } }
        ] };
        var decimalChart = sets[1].Difficulties[0];
        sets[1] = sets[1] with { Difficulties = [
            decimalChart with { Metadata = decimalChart.Metadata with { Osu = decimalChart.Metadata.Osu! with { StarRating = 3.996 } } },
            sets[1].Difficulties[1]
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
            !Ids(Sorted("sr>=4 sr<=6")).SequenceEqual(expected.Where(id => Math.Round(stars.Value(id)!.Value, 2) is >= 4 and <= 6)) ||
            !Ids(Sorted("format=osu!mania sr>=3 bpm>=100", 7)).SequenceEqual(
                expected.Where(id => id % 2 == 1 && stars.Value(id) >= 3 && id / 2 % 160 >= 20)))
            throw new Exception("A full rating order and its filtered subsets must keep the same tie order");
        try { Sorted("", token: new(true)); throw new Exception("Cached rating order ignored cancellation"); }
        catch (OperationCanceledException) { }

        foreach (int keys in new[] { 4, 7, 0, 4 })
        foreach (string text in new[] { "sr>=4", "sr<=4", "sr>=4 sr<=4", "sr>=6 sr<=3", "sr>=4.00005", "sr!=4" })
        {
            var terms = SongTerm.Split(text);
            bool Accept(int id) => (keys == 0 || index.Charts[id].Metadata.Keys == keys) &&
                terms.All(term => term.MatchesNumber(stars.Value(id)!.Value));
            if (!Ids(Sorted(text, keys)).SequenceEqual(expected.Where(Accept)))
                throw new Exception($"Wrong sorted slider bounds: {keys}K {text}");
            var groups = query.Run(text, keys, 0, 0, history, -1, 0, default).Groups;
            if (!groups.SelectMany(g => g.Charts).SequenceEqual(Enumerable.Range(0, index.Charts.Length).Where(Accept)))
                throw new Exception($"Wrong grouped slider bounds: {keys}K {text}");
        }
        SongGroup[] Range() => query.Run("sr>=2", 4, 0, 0, history, -1, 0, default).Groups;
        var warm = Range();
        if (!ReferenceEquals(warm, Range())) throw new Exception("Completed range was rebuilt");

        // An excluded imported rating should not trigger a read even for an SV query.
        Sorted("id=1 sr>9 sv=yes");
        if (!stars.Pending(0)) throw new Exception("A known star mismatch caused a chart read");
        stars.Resolve(0, default);
        if (Range().Length != warm.Length - 1) throw new Exception("The range retained a failed imported rating");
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

    private static void CheckRelevance(SongHistory history, string directory)
    {
        var sets = LibrarySample.Create(300);
        void Song(int i, string title, string artist = "", string tags = "", string mapper = "", string? unicode = null)
        {
            var levels = sets[i].Difficulties.Select(c => c with { Metadata = c.Metadata with
            {
                Title = title, TitleUnicode = unicode, Artist = artist, Creator = mapper,
                Osu = c.Metadata.Osu! with { Tags = tags, StarRating = 6 }
            } }).ToArray();
            sets[i] = sets[i] with { Difficulties = levels };
        }

        Song(0, "2019 Guy", tags: "penguinz0");
        Song(1, "Angel's Salad", mapper: "Penguinosity");
        Song(2, "Button", "PENGUIN RESEARCH");
        Song(3, "Club Penguin");
        Song(4, "Penguin (Remix)");
        Song(5, "Penguin");
        Song(6, "Translated", unicode: "Penguin");
        Song(7, "A Hand Collection", mapper: "Seiran-");
        Song(8, "Another", tags: "on and on seira");
        Song(9, "On And On!! feat. Jenga", mapper: "Seiran-");
        var index = new SongIndex(sets);
        var stars = new SongStars(index, new StarCache(directory), StarAlgorithm.Osu, ManiaModSet.Empty, false);
        var query = new RatedSongQuery(index, stars);
        SongPage Find(string text, SongOrder order = SongOrder.Title) =>
            query.Run(text, 4, SongShelf.All, order, history, -1, PackKind.All, default);
        var penguin = Find("penguin");
        if (penguin.BestMatchCount != 2 || !penguin.Groups.Select(g => g.Id).SequenceEqual([5, 6, 4, 3, 2, 1, 0]))
            throw new Exception("Search should prefer titles in either language, then artist and chart over tags");
        foreach (string text in new[] { "ON AND ON", "sr>=5.5 ON  and on seira", "seira on and on 4K" })
        {
            var page = Find(text);
            if (page.BestMatchCount != 1 || page.Groups[0].Id != 9 ||
                !page.Groups.Any(g => g.Id == 7) || !page.Groups.Any(g => g.Id == 8))
                throw new Exception($"A title phrase should outrank scattered matches: {text}");
        }
        if (Find("tag=penguin").Groups.Single().Id != 0 || Find("penguin", SongOrder.Bpm).Groups[0].Id != 0 ||
            Find("").Groups[0].Id != 0)
            throw new Exception("Relevance changed explicit filters, BPM order or the original browse view");
    }
}
