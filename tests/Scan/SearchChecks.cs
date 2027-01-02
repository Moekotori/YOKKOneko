using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class SearchChecks
{
    public static async Task Verify(string directory)
    {
        var sets = LibrarySample.Create(317);
        var pair = sets[17].Difficulties;
        sets[17] = new("multilingual", [
            pair[0] with { Metadata = pair[0].Metadata with
            {
                Title = "ÉCOLE Σίσυφος 𐐀", TitleUnicode = "星の夜空", ArtistUnicode = "カナ",
                CommonBpm = 155.12345, PlayableLengthMs = 90555, Osu = pair[0].Metadata.Osu! with
                { Tags = "föö bar", StarRating = null }
            } },
            pair[1] with { Metadata = pair[1].Metadata with
            {
                Format = ChartFormat.Bms, Keys = 5, HasBmsSamples = true, Osu = null, PlayLevel = "12",
                Title = "あいう Alpha 42 ſz mania 4k", InitialBpm = null, EndTimeMs = null
            } }
        ]);
        var bms = sets[17].Difficulties[1];
        sets[17] = sets[17] with { Difficulties = [..sets[17].Difficulties,
            bms with { File = new("17/ten.bms"), Metadata = bms.Metadata with { Keys = 10, HasScratch = true } },
            bms with { File = new("17/fourteen.bmson"), Metadata = bms.Metadata with { Keys = 14 } }] };
        var index = new SongIndex(sets);
        var history = new SongHistory(directory);
        CheckPostingPages(history);
        SearchOrderChecks.Run(history, directory);
        history.Toggle("multilingual");
        history.Played("multilingual");
        await history.FlushAsync();
        // The small shards take the exact scalar path, the combined index uses bitmaps.
        var shards = sets.Chunk(103).Select(chunk => new SongIndex(chunk)).ToArray();
        string[] queries =
        [
            "", "や", "夜空", "𐐨", "École", "ΣΊΣΥΦΟΣ", "Éco カナ", "föö", "föö Alpha", "alpha 5k",
            "m", "Ma", "Z", "sZ", "ſz", "k", "K", "zz", "hY", "Hy keys=7", "Ma z", "5",
            "title=星の夜", "title=𐐨", "title=42", "title=\"Signal 00031\"", "title!=Signal",
            "artist=カナ", "artist==\"Band 0\"", "mapper==\"Mapper 1\"", "creator!=Mapper",
            "diff=HY", "source=arc", "tag=föö", "tag!=original", "title=mapper", "title=5k",
            "7k", "4k", "5k", "mania", "bms", "rhythm", "signal 00031", "1", "000035", "+35", "42",
            "hyper Mapper", "id=35", "set=18", "id==35.00001", "https://osu.ppy.sh/beatmapsets/18#mania/35",
            "osu.ppy.sh/s/18", "key=4 bpm>=150 stars<6 length>=1:30", "keys=5", "keys>4", "keys!=5",
            "ar>5 hp<6 cs>=4 od<=7", "stars!=5", "bpm>155.1234", "bpm=155.1234", "length=90",
            "sr=5 hyper", "length>=0", "id>629", "stars<1e+20", "no_such_song", "   ",
            "dp", "DP 转盘", "10k", "14k", "scratch keys=10", "key=14",
            "format=bms", "format=BMSON keys=14", "format=osu!mania", "format!=BMS",
            "scratch=yes", "scratch=no", "format=bms scratch=yes", "format=bmson scratch=no",
            "scratch!=no", "scratch!=bad", "format!=BMSON keys>4 ma", "keys=7.00001", "keys<4.00001",
            "ma hy", "ma sz", "format==osu!mania hy bpm>100", "format=no-such-format", "keys!=7 keys>=5"
        ];
        foreach (int width in new[] { 0, 4, 5, 7, 10, 14 })
        foreach (string text in queries)
        {
            string[] Results(SongIndex source) => source.Query(text, width, SongShelf.All, SongOrder.Title, history)
                .SelectMany(row => row.Charts.Select(id => row.Key + ":" + SongHistory.Identity(source.Charts[id])))
                .ToArray();
            if (!Results(index).SequenceEqual(shards.SelectMany(Results)))
                throw new Exception($"Search mismatch: {text}, {width}K");
        }

        if (!ReferenceEquals(index.Groups, index.Query("ma", 0, SongShelf.All, SongOrder.Title, history)))
            throw new Exception("An all-matching pair should share the browse view");
        var results = index.Query("alpha", 5, SongShelf.Favourites, SongOrder.Title, history);
        if (index.Five != 1 || index.Seven != sets.Length - 1 ||
            index.Query("alpha", 7, SongShelf.All, SongOrder.Title, history).Length != 0 ||
            index.Query("alpha 7k", 0, SongShelf.All, SongOrder.Title, history).Length != 0 ||
            index.Query("scratch=yes", 0, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 1 }] ||
            index.Query("scratch=no", 0, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 2 }] ||
            index.Query("scratch=yes format=BMS", 10, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 1 }])
            throw new Exception("Source key count and scratch lanes must filter independently");
        if (index.Query("format=bms", 0, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 2 }] ||
            index.Query("format=BMSON keys=14", 0, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 1 }])
            throw new Exception("Exact format selection must distinguish BMS from BMSON");
        if (index.Double != 2 || index.Query("dp 转盘", 0, SongShelf.All, SongOrder.Title, history)
                is not [{ Key: "multilingual", Charts.Length: 1 }])
            throw new Exception("Double-play search lost the source layout");
        if (results is not [{ Key: "multilingual", Charts.Length: 1 }] ||
            index.Charts[results[0].Charts[0]].Metadata.Keys != 5 ||
            index.Query("föö alpha", 0, SongShelf.All, SongOrder.Title, history).Length != 0 ||
            index.Query("", 0, SongShelf.Recent, SongOrder.Title, history).Length != 1)
            throw new Exception("Shelf isolation, cross-difficulty search, or BMS source width");
        history.Toggle("multilingual");
        CheckGrouping(index, history, directory);
        await history.FlushAsync();
        if (index.Query("", 0, SongShelf.Favourites, SongOrder.Title, history).Length != 0)
            throw new Exception("Stale favourite");
        var sorted = index.Query("", 4, SongShelf.All, SongOrder.Bpm, history);
        if (sorted.Length != sets.Length || sorted[0].Id != 0 || sorted[1].Id != 160 ||
            !ReferenceEquals(sorted, index.Query("", 4, SongShelf.All, SongOrder.Bpm, history)) ||
            !ReferenceEquals(sorted, index.Query("ma", 4, SongShelf.All, SongOrder.Bpm, history)))
            throw new Exception("Stable filtered sort");
        var many = new SongIndex([new BeatmapSet("many", [pair[0], sets[1].Difficulties[0], pair[1]])]);
        var byArtist = many.Query("", 4, SongShelf.All, SongOrder.Artist, history).Single();
        if (byArtist.Charts.Length != 2 || !ReferenceEquals(byArtist,
                many.Query("", 4, SongShelf.All, SongOrder.Difficulty, history).Single()))
            throw new Exception("Different sorts duplicated a filtered song");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            index.Query("", 4, SongShelf.All, SongOrder.Bpm, history, cancelled.Token);
            throw new Exception("A cached view ignored cancellation");
        }
        catch (OperationCanceledException) when (cancelled.IsCancellationRequested) { }
        await Task.WhenAll(Enumerable.Range(0, 12).Select(n => Task.Run(() =>
        {
            var rows = index.Query("original ar=6", n % 2 == 0 ? 4 : 7, SongShelf.All, SongOrder.Artist, history);
            if (rows.Length != sets.Length - 1 || rows.Any(row => row.Charts.Length != 1))
                throw new Exception("Concurrent result leaked across requests");
        })));
    }

    private static void CheckPostingPages(SongHistory history)
    {
        // Two full pages and one partial word. Match on both sides of a page
        // boundary, plus the last bit in a full word and the final difficulty.
        var sets = LibrarySample.Create(4097);
        int[] targets = [63, 4095, 4096, 8191, 8193];
        foreach (int id in targets)
        {
            var pair = sets[id / 2].Difficulties.ToArray();
            var chart = pair[id % 2];
            pair[id % 2] = chart with { Metadata = chart.Metadata with { Title = "Xz 音符 98377" } };
            sets[id / 2] = sets[id / 2] with { Difficulties = pair };
        }
        var index = new SongIndex(sets);
        int[] Find(string query) => index.Query(query, 0, SongShelf.All, SongOrder.Title, history)
            .SelectMany(row => row.Charts).ToArray();
        if (!Find("xz").SequenceEqual(targets) || !Find("音符").SequenceEqual(targets) ||
            !Find("98377").SequenceEqual(targets) || !Find("id=8194").SequenceEqual([8193]) ||
            !Find("4097").Contains(4096) || Find("ma").Length != index.Charts.Length ||
            !Find("xz keys=7 bpm>0").SequenceEqual(targets.Where(i => (i & 1) != 0)))
            throw new Exception("Compressed search pages lost a sparse, dense or numeric result");

        var added = sets[0].Difficulties[0] with
        {
            File = new("new.osu"), OsuMd5 = new string('c', 32),
            Metadata = sets[0].Metadata with { Title = "Xz Arrival", BeatmapId = 991111 }
        };
        var edits = sets.ToList();
        var previous = index;
        edits.Insert(0, new("arrival", [added]));
        VerifyDelta();
        edits.RemoveAt(1320);
        VerifyDelta();
        edits.RemoveAt(0);
        VerifyDelta();
        var replaced = edits[0].Difficulties.ToArray();
        replaced[0] = replaced[0] with { Metadata = added.Metadata };
        edits[0] = edits[0] with { Difficulties = replaced };
        VerifyDelta();
        if (!Find("xz").SequenceEqual(targets)) throw new Exception("Old search view mutated");

        void VerifyDelta()
        {
            var scan = new ScanResult(edits.SelectMany(s => s.Difficulties).ToArray(), [], default, true)
                { Sets = edits.ToArray() };
            var next = new SongIndex(scan, default, "", previous);
            var rebuilt = new SongIndex(scan);
            if (next.Search.ReusedTextRows < 4096) throw new Exception("Small edit rebuilt the search index");
            foreach (var term in new[] { "xz", "音符", "ma", "98377", "id=8194", "xz keys=7 bpm>0", "arrival", "991111", "id=991111" })
            {
                IEnumerable<int> Matches(SongIndex songs) => songs.Query(term, 0, SongShelf.All, SongOrder.Title, history)
                    .SelectMany(g => g.Charts);
                if (!Matches(next).SequenceEqual(Matches(rebuilt))) throw new Exception("Shifted postings: " + term);
            }
            previous = next;
        }
    }

    private static void CheckGrouping(SongIndex index, SongHistory history, string directory)
    {
        var stars = new SongStars(index, new StarCache(directory), StarAlgorithm.Osu, ManiaModSet.Empty, false);
        SongPage Find(string text, PackKind kind) => new RatedSongQuery(index, stars)
            .Run(text, 0, SongShelf.Packs, SongOrder.Title, history, -1, kind, default);
        var all = Find("", PackKind.Artist);
        var filtered = Find("title=Alpha", PackKind.Artist);
        if (all.Source == null || !ReferenceEquals(all.Source, filtered.Source) ||
            filtered.Packs is not [{ Songs: [{ Key: "multilingual" }] }] ||
            Find("title=Signal", PackKind.Artist).Packs.Sum(p => p.ChartCount) != (index.Groups.Length - 1) * 2)
            throw new Exception("Grouped searches must reuse the full membership, not the previous matches");
        var widths = Find("4K format=osu!mania keys=4", PackKind.Keys);
        if (widths.Packs is not [{ Name: "4k" }] || widths.Packs[0].ChartCount != index.Four ||
            widths.Source!.Sum(p => p.ChartCount) != index.Charts.Length)
            throw new Exception("Key groups must retain individual memberships when the group name matches");
        var chart = index.Charts[0];
        history.EditCollection("", "Saved", chart);
        var first = Find("saved", PackKind.Collection);
        history.EditCollection("Saved", "Saved", index.Charts[1]);
        var next = Find("sa", PackKind.Collection);
        if (first.Packs is not [{ ChartCount: 1 }] || next.Packs is not [{ ChartCount: 2 }] ||
            ReferenceEquals(first.Source, next.Source))
            throw new Exception("A local collection edit must invalidate the cached grouping");
        history.EditCollection("Saved", "", chart);
    }
}
