using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class OsuPlaceholderChecks
{
    public static void Run(string directory)
    {
        var history = new SongHistory(directory);
        foreach (int size in new[] { 4, 300 })
        {
            var sets = LibrarySample.Create(size);
            var sample = sets[0].Difficulties[0];
            IndexedChart Map(string name, int notes) => sample with
            {
                Metadata = sample.Metadata with { Artist = "Various Artists", Difficulty = name, NoteCount = notes, HoldCount = 0 }
            };
            sets[0] = new("speed", [Map("(Marathon) - Delete", 1), Map("Scarlet Tempest", 400)]);
            sets[1] = new("empty", [Map("DELETE IT", 2), Map("DeleteUponDownload", 18)]);
            sets[2] = new("keep", [Map("Delete", 800), Map("[deleted]", 2), Map("Normal", 1)]);
            var index = new SongIndex(sets);
            int[] Find(string text, int keys = 0) => index.Query(text, keys, SongShelf.All, SongOrder.Title, history)
                .SelectMany(g => g.Charts).Where(id => id < 7).ToArray();
            if (!Find("").SequenceEqual([1, 4, 5, 6]) || !Find("keys=4", 4).SequenceEqual([1, 4, 5, 6]) ||
                !Find("title=Signal").SequenceEqual([1, 4, 5, 6]) || !Find("diff=delete").SequenceEqual([0, 2, 3, 4, 5]))
                throw new Exception("Placeholder visibility changed across browse and search");
            var stars = new SongStars(index, new StarCache(directory), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            var query = new RatedSongQuery(index, stars);
            var packs = query.Run("", 0, SongShelf.Packs, SongOrder.Title, history, -1, PackKind.Artist, default);
            var pack = packs.Packs.Single(p => p.Name == "V");
            if (pack.ChartCount != 4 || pack.Songs.Length != 2 || pack.Songs[0].Charts[0] != 1)
                throw new Exception("Placeholder leaked into pack count or first difficulty");
        }
    }
}
