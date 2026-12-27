using YokkoNeko.Core;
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
                Title = "あいう Alpha 42", InitialBpm = null, EndTimeMs = null
            } }
        ]);
        var bms = sets[17].Difficulties[1];
        sets[17] = sets[17] with { Difficulties = [..sets[17].Difficulties,
            bms with { File = new("17/ten.bms"), Metadata = bms.Metadata with { Keys = 10, HasScratch = true } },
            bms with { File = new("17/fourteen.bmson"), Metadata = bms.Metadata with { Keys = 14 } }] };
        var index = new SongIndex(sets);
        var history = new SongHistory(directory);
        history.Toggle("multilingual");
        history.Played("multilingual");
        await history.FlushAsync();
        // The small shards take the exact scalar path, the combined index uses bitmaps.
        var shards = sets.Chunk(103).Select(chunk => new SongIndex(chunk)).ToArray();
        string[] queries =
        [
            "", "や", "夜空", "𐐨", "École", "ΣΊΣΥΦΟΣ", "Éco カナ", "föö", "föö Alpha", "alpha 5k",
            "7k", "4k", "5k", "mania", "bms", "rhythm", "signal 00031", "1", "000035", "+35", "42",
            "hyper Mapper", "id=35", "set=18", "id==35.00001", "https://osu.ppy.sh/beatmapsets/18#mania/35",
            "osu.ppy.sh/s/18", "key=4 bpm>=150 stars<6 length>=1:30", "keys=5", "keys>4", "keys!=5",
            "ar>5 hp<6 cs>=4 od<=7", "stars!=5", "bpm>155.1234", "bpm=155.1234", "length=90",
            "sr=5 hyper", "length>=0", "id>629", "stars<1e+20", "no_such_song", "   ",
            "dp", "DP 转盘", "10k", "14k", "scratch keys=10", "key=14",
            "format=bms", "format=BMSON keys=14", "format=osu!mania", "format!=BMS",
            "scratch=yes", "scratch=no", "format=bms scratch=yes", "format=bmson scratch=no"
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
        await history.FlushAsync();
        if (index.Query("", 0, SongShelf.Favourites, SongOrder.Title, history).Length != 0)
            throw new Exception("Stale favourite");
        var sorted = index.Query("", 4, SongShelf.All, SongOrder.Bpm, history);
        if (sorted.Length != sets.Length || sorted[0].Id != 0 || sorted[1].Id != 160 ||
            !ReferenceEquals(sorted, index.Query("", 4, SongShelf.All, SongOrder.Bpm, history)))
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
}
