using YokkoNeko.Core;
using YokkoNeko.Library;

// The benchmark and scalar-vs-bitmap checks use the same deterministic song distribution.
internal static class LibrarySample
{
    public static BeatmapSet[] Create(int count)
    {
        var songs = new BeatmapSet[count];
        for (int i = 0; i < songs.Length; i++)
        {
            var audio = new LibraryFile($"{i}/music.ogg");
            var metadata = new ChartMetadata(ChartFormat.OsuMania, $"Signal {i:D5}", $"Band {i * 31 % 719}",
                $"Mapper {i % 83}", "Normal", 4, 300, 10, 80 + i % 160, 60000 + i % 96 * 1000,
                "music.ogg", null, TitleUnicode: i % 91 == 0 ? "夜空の星" : "音楽",
                BeatmapId: 2 * i + 1, BeatmapSetId: i + 1,
                Osu: new("Arcade", "original electronic rhythm", 4, 7, 6, 5, 2 + i % 7));
            IndexedChart Make(ChartMetadata m) => new(ChartSource.Local, new($"{i}/{m.Keys}.osu"),
                null, m, audio, null, null, 512, 0, m.BeatmapId!.Value.ToString("X32"));
            songs[i] = new($"song:{i}", [Make(metadata), Make(metadata with
                { Keys = 7, Difficulty = "Hyper", BeatmapId = 2 * i + 2, Osu = metadata.Osu! with { CircleSize = 7 } })]);
        }
        return songs;
    }
}
