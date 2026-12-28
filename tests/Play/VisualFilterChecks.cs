using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class VisualFilterChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Visual filters: " + message);
    }

    public static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("neko-visuals-");
        try
        {
            string root = folder.FullName;
            void Put(string path, string content) => File.WriteAllText(Path.Combine(root, path), content);
            void Map(string version, string events) => Put(version + ".osu", $"""
                osu file format v14
                [General]
                Mode: 3
                AudioFilename: music.ogg
                [Metadata]
                Title: Same Song
                Artist: Unit
                Creator: Test
                Version: {version}
                [Difficulty]
                CircleSize: 4
                [Events]
                {events}
                [TimingPoints]
                0,500,4,1,0,100,1,0
                [HitObjects]
                64,192,1000,1,0,0:0:0:0:
                """);
            Put("music.ogg", "OggS");
            Put("movie.mp4", "sample");
            Map("Still", "0,0,cover.png\n//Storyboard Layer 0\nSample,50,0,h.wav\nVideo,0,missing.mp4");
            Map("Movie", "1,-120,movie.mp4");
            Map("Draw", "Sprite,Foreground,Centre,dot.png,320,240\n F,0,0,500,1");
            Map("Both", "0,50,movie.mp4\n6,0,1,dot.png,320,240,2,100\n_F,0,0,500,1");
            Put("test.qua", """
                Mode: Keys4
                Title: Clip
                AudioFile: music.ogg
                BackgroundFile: movie.mp4
                HitObjects: [{Lane: 1, StartTime: 1000}]
                """);
            var index = new SongIndex(await ChartScanner.ScanAsync(root));
            var history = new SongHistory(root);
            var stars = new SongStars(index, new(root), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            var query = new RatedSongQuery(index, stars);
            int[] Search(string text) => query.Run(text, 4, 0, 0, history, -1, 0, default)
                .Groups.SelectMany(g => g.Charts).ToArray();
            string One(string text) => index.Charts[Search("format=osu!mania " + text).Single()].Metadata.Difficulty;
            Check(One("storyboard=yes video=1") == "Both" && One("SB:0 has:video") == "Movie" &&
                One("storyboard!=false video=no") == "Draw" && One("-has:storyboard video=false") == "Still",
                "difficulty-specific combinations, aliases, missing video and static artwork");
            Check(Enumerable.Range(0, index.Charts.Length).All(stars.Pending), "media filters do not calculate stars");
            Check(One("sb=true video=0 sr>=0") == "Draw", "combine with calculated stars");
            Check(query.Run("sb=yes", 4, SongShelf.Packs, 0, history, -1, PackKind.Artist, default)
                .Packs.Single().ChartCount == 2, "grouped search");
            var edited = RatedSongQuery.WithFlag("\"Same Song\" sb!=false video=1", "storyboard", 0);
            Check(RatedSongQuery.Flags(edited).Single(p => p.Key == "storyboard").Value == 0 && One(edited) == "Movie" &&
                RatedSongQuery.WithFlag(edited, "storyboard", -1) == "\"Same Song\" video=1", "edit one field");
            Check(RatedSongQuery.ClearFlags(edited + " sv=1 -has:dan keys=4") == "\"Same Song\" keys=4", "clear chart filters");
            var quaver = index.Charts[Search("format=Quaver video=yes").Single()];
            using var video = PlayFiles.Open(quaver, default, storyboard: false, video: true);
            Check(video.Videos is [{ StartMs: 0 }] && quaver.Background == null, "direct movie background");
            using var off = PlayFiles.Open(quaver, default, video: false);
            Check(off.VideoPath == null && off.Chart.Storyboard == null, "direct movie disabled");
            Put("Unit - Same Song (Test).osb", "[Events]\n4,0,1,s.png,320,240\n F,0,0,100,1");
            var refreshed = new SongIndex(await ChartScanner.ScanAsync(root));
            Check(refreshed.Query("storyboard=yes", 4, 0, 0, history).Sum(g => g.Charts.Length) == 4,
                "shared script refresh independent of .osu hashes");
            var bytes = File.ReadAllText(Path.Combine(root, "Still.osu")).Replace("music.ogg", "movie.mp4")
                .Replace("Video,0,missing.mp4", "");
            Check(ChartReader.ReadMania(System.Text.Encoding.UTF8.GetBytes(bytes)).Storyboard?.Video is
                { Path: "movie.mp4", StartMs: 0 }, "MP4 track without a Video event");
            Check(ChartReader.ReadMania(System.Text.Encoding.UTF8.GetBytes(bytes.Replace("0,0,cover.png", "Video,80,movie.mp4")))
                .Storyboard?.Videos is [{ StartMs: 80 }], "authored video takes precedence");
            const string bms = "#BPM 120\n#BMP01 still.png\n#BMP02 movie.mp4\n#00004:0102\n#00111:01";
            var data = System.Text.Encoding.UTF8.GetBytes(bms);
            Check(ChartReader.ReadPlayable(data, ".bms", 0, readVideo: false).Storyboard is { Images.Length: 1, Videos.Length: 0 } &&
                ChartReader.ReadPlayable(data, ".bms", 0, readStoryboard: false, readVideo: true).Storyboard is
                    { Images.Length: 0, Videos.Length: 1 }, "independent BGA planes");
            Console.WriteLine("PASS: storyboard and video filters, independent playback and index refresh");
        }
        finally { folder.Delete(true); }
    }
}
