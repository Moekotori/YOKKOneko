using System.IO.Compression;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class BgaChecks
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("BGA " + detail);
    }

    public static async Task Run()
    {
        Layers();
        Poor();
        Bmson();
        Video();
        await KeyAnimationChecks.Run();
        BgaGifChecks.Run();
        await Seek();
        await Assets();
        Console.WriteLine("PASS: BGA sheets, layer keys, cuts, POOR, replay clock, directory and ZIP assets");
    }

    private static void Layers()
    {
        var chart = ChartReader.ReadPlayable("""
            #BASE 62
            #BPM 120
            #STOP01 48
            #BMP0a sheet.png
            #BMP0A clip.mpg
            #BGA11 0a 32 20 160 84 120 12
            #@BGA12 0a 32 20 128 64 120 12
            #EXBMP13 222,10,20,30 layer.png
            #ARGB01 128,1,2,3
            #00004:110A00FF
            #00007:1200FF00
            #0000a:130000FF
            #0000B:00008040
            #000A3:0001
            #00009:00010000
            #00111:01
            """u8, ".bml");
        var player = new StoryboardPlayer(chart.Storyboard!);
        var layers = player.DrawBga(0);
        Check(chart is { Keys: 4, Count: 1, EndMs: 2500 } && layers.Length == 3 &&
            layers[0] is { Plane: BgaPlane.Base, ColourKey: null, Region: { Width: 128, Height: 64, Left: 120 } } &&
            layers[1] is { Plane: BgaPlane.Layer, ColourKey: 0 } && layers[1].Region == layers[0].Region &&
            layers[1].Image == layers[0].Image && layers[2] is { Plane: BgaPlane.Layer2, Opacity: 222, ColourKey: 0x0a141e },
            "BASE62, shared atlas, coordinate forms, layering and key override");
        Check(new BgaRegion(-5, 8, 40, 30, 222, -4).Clip(20, 48) == new BgaRegion(0, 12, 20, 26, 227, 0) &&
            new BgaRegion(2, 3, 4, 5, 256, 0).Clip(12, 12) == default, "crop and stage intersection");
        Check(player.Board.Videos is [{ Path: "clip.mpg", StartMs: 500, EndMs: 2000 }] &&
            player.DrawBga(500) is [{ Image: BgaCue.Movie }, _, _] &&
            player.DrawBga(1499) is [{ Opacity: 255 }, _, _] &&
            player.DrawBga(1500) is [{ Opacity: 128 }, { Plane: BgaPlane.Layer2, Opacity: 128, ColourKey: 0x010203 }] &&
            player.DrawBga(2000) is [{ Image: BgaCue.Black }] && player.DrawBga(-1).IsEmpty,
            "STOP, opacity without movie restart, exact clear and seek before chart");
        for (int i = 0; i < 50; i++) player.DrawBga(i * 50);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) player.DrawBga(i * 5);
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "allocation-free timeline lookup");
    }

    private static void Poor()
    {
        const string map = """
            #BPM 120
            #BMP00 default.png
            #BMP01 base.png
            #BMP02 miss.webm
            #BMP03 layer.avi
            #00004:01
            #00007:03
            #00006:0002
            #00111:01
            """;
        StoryboardPlayer Reader(int mode) => new(ChartReader.ReadPlayable(
            Encoding.UTF8.GetBytes($"#POORBGA {mode}\n" + map), ".bms").Storyboard!);
        var player = Reader(0);
        player.Miss(950);
        Check(player.Frame(945) is [{ Layer: StoryLayer.Background }] &&
            player.Board.Images[player.Frame(1010)[0].Image] == "default.png" &&
            player.Frame(1300) is [{ Layer: StoryLayer.Background }], "default poor across a change and exclusive end");
        player.Miss(1400);
        player.Publish();
        Check(player.DrawBga(1400) is [_, _, { Plane: BgaPlane.Poor, Image: BgaCue.Movie }] &&
            player.Board.Videos is [{ Plane: BgaPlane.Layer }, { Plane: BgaPlane.Poor, StartMs: 1000 }],
            "POOR video above an active movie");
        player.Reset();
        Check(player.DrawBga(1400).Length == 2 && double.IsNegativeInfinity(player.LastMiss), "restart");
        player = Reader(1);
        player.Miss(200);
        Check(player.Frame(400).Length == 2 && player.DrawBga(400)[^1].ColourKey == 0, "POOR overlay");
        player = Reader(2);
        player.Miss(1000);
        Check(player.Frame(1001).Length == 1 && player.Board.Videos.Length == 1 &&
            player.Board.Images.Length == 1 && !player.Board.Bga!.HasPoor, "disabled POOR avoids reads");
    }

    private static void Bmson()
    {
        var chart = ChartReader.ReadPlayable("""
            {"info":{"init_bpm":120},"sound_channels":[{"name":"a.wav","notes":[{"x":1,"y":0}]}],
             "bga":{"bga_header":[{"id":0,"name":"old.png"},{"id":0,"name":"black.png"},{"id":1,"name":"movie.webm"}],
             "layer_events":[{"id":1,"y":0},{"id":0,"y":0},{"id":0,"y":-1},null],
             "poor_events":[{"y":0,"id":1}],"bga_events":[{"y":2880,"id":1}]}}
            """u8, ".bmson");
        var player = new StoryboardPlayer(chart.Storyboard!);
        Check(player.Board.Images is ["black.png"] && player.DrawBga(0) is [{ ColourKey: null }] &&
            player.DrawBga(6000) is [{ Plane: BgaPlane.Base, Image: BgaCue.Movie }, _] &&
            player.Board.Videos is [{ Plane: BgaPlane.Poor }, { Plane: BgaPlane.Base, StartMs: 6000 }],
            "explicit alpha, id zero, optional bad records, last declaration and authored outro");
    }

    private sealed class Clip : IVideoDecoder
    {
        private int frame;
        public int Width => 1;
        public int Height => 1;
        public bool BottomUp => false;
        public double DurationMs => 400;
        public bool Seek(double ms) => (frame = (int)(ms / 100)) < 4;
        public bool Read(byte[] pixels, out double timeMs, out double durationMs)
        {
            timeMs = frame * 100;
            durationMs = 100;
            if (frame == 4) return false;
            pixels[0] = (byte)frame++;
            return true;
        }
        public void Dispose() { }
    }

    private static void Video()
    {
        using var tracks = new VideoTracks([new("back", 0, Plane: BgaPlane.Underlay),
            new("miss", 100, 3000, BgaPlane.Poor)], _ => new Clip());
        void Expect(BgaPlane plane, double ms, double? trigger, byte expected) =>
            Check(SpinWait.SpinUntil(() => tracks[plane]!.Present(ms, out var frame, trigger) &&
                frame?.Pixels[0] == expected, 600), $"frame {expected} on {plane} at {ms}");
        Expect(BgaPlane.Underlay, 250, null, 2);
        Expect(BgaPlane.Underlay, 420, null, 0);
        Expect(BgaPlane.Poor, 1900, 1700, 2);
        Expect(BgaPlane.Poor, 2100, 2090, 0);
        Expect(BgaPlane.Poor, 3075, 2950, 1);
        var header = ChartReader.ReadPlayable("""
            #BPM 120
            #VIDEOFILE back.avi
            #VIDEOf/s 20
            #VIDEODLY 1
            #VIDEOCOLORS 15
            #SEEK01 200
            #00005:0001
            #00111:01
            """u8, ".bms").Storyboard!;
        using var bottom = new VideoTracks(header.Videos, _ => new Clip());
        Check(new StoryboardPlayer(header).DrawBga(0) is [{ ColourDepth: 15 }], "VIDEOFILE colour depth");
        var film = bottom[BgaPlane.Underlay]!;
        Check(header.Videos is [{ Playback: { FirstFrame: 1, FrameRate: 20 }, EndMs: 1000 },
            { Playback: { FirstFrame: 0, SeekMs: 200 }, StartMs: 1000 }], "VIDEOFILE directives and seek boundary");
        Check(SpinWait.SpinUntil(() => film.Present(50, out var f) && f?.Pixels[0] == 2, 600), "authored FPS");
        Check(SpinWait.SpinUntil(() => film.Present(160, out var f) && f?.Pixels[0] == 0, 600), "authored FPS loop");
        Check(SpinWait.SpinUntil(() => film.Present(1050, out var f) && f?.Pixels[0] == 3, 600), "absolute 05 seek");
        var movie = ChartReader.ReadPlayable("""
            #BPM 120
            #MOVIE first.avi
            #BMP01 still.png
            #BMP02 next.mpg
            #00004:0102
            #00111:01
            """u8, ".bms").Storyboard!;
        using var main = new VideoTracks(movie.Videos, _ => new Clip());
        var player = main[BgaPlane.Base]!;
        Check(movie.Images.Length == 0 && movie.Videos is [{ EndMs: 1000 }, { StartMs: 1000 }] &&
            SpinWait.SpinUntil(() => player.Present(910, out var f) && f?.Pixels[0] == 3, 600) &&
            player.Present(950, out _) &&
            SpinWait.SpinUntil(() => player.Present(1000, out var f) && f?.Pixels[0] == 0, 600),
            "MOVIE holds its last frame until a 04 movie replaces it");
    }

    private static async Task Seek()
    {
        var chart = ChartReader.ReadPlayable("#BPM 120\n#BMP00 poor.png\n#00011:01\n#00111:01"u8, ".bms");
        var profile = new JudgementProfile(JudgeStyle.Bms7, 3);
        var replay = new PlayReplay(ChartFormat.Bms, "bga", "", 4, profile, ManiaModSet.Empty, [], local: true);
        await using var audio = new AudioSession(new Clock());
        var watch = new PlaySession(chart, audio, new("track", 0, "", 48000, 0), replay: replay);
        foreach (int ms in new[] { 1200, 310, 100, 900 })
        {
            await watch.SeekReplayAsync(ms, default);
            Check(watch.Storyboard!.Frame(ms).Length == (ms == 310 ? 1 : 0), "replay deadline at " + ms);
            await watch.StopAsync();
        }
        var player = new StoryboardPlayer(chart.Storyboard!);
        var judge = new Judgement(chart, profile: profile) { MistakeAt = player.Miss };
        judge.Apply(new(180, 0, true));
        Check(judge.Result.Ok == 1 && player.Frame(190).Length == 1 && player.LastMiss == 180,
            "BMS BAD without converting the result to a Miss");
    }

    private static async Task Assets()
    {
        var folder = Directory.CreateTempSubdirectory("neko-bga-");
        try
        {
            var files = new Dictionary<string, byte[]>
            {
                ["layers.bms"] = """
                    #BPM 120
                    #WAV01 quiet.wav
                    #BMP01 still.bmp
                    #BMP02 cut.avi
                    #BMP03 cut
                    #BMP04 ../outside.png
                    #00004:01020304
                    #00011:01
                    """u8.ToArray(),
                ["still.png"] = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aY7sAAAAASUVORK5CYII="),
                ["cut.mp4"] = [1, 2, 3], ["quiet.wav"] = [4]
            };
            string archive = Path.Combine(folder.FullName, "set.zip");
            var set = folder.CreateSubdirectory("set");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                foreach (var (name, bytes) in files)
                {
                    File.WriteAllBytes(Path.Combine(set.FullName, name), bytes);
                    using var member = zip.CreateEntry("set/" + name.ToUpperInvariant()).Open();
                    member.Write(bytes);
                }
                using var outside = zip.CreateEntry("outside.png").Open();
                outside.Write(files["still.png"]);
            }
            File.WriteAllBytes(Path.Combine(folder.FullName, "outside.png"), files["still.png"]);
            foreach (var path in new[] { set.FullName, archive })
            {
                var item = (await ChartScanner.ScanAsync(path)).Charts.Single();
                using var disabled = PlayFiles.Open(item, default, storyboard: false);
                Check(disabled.Chart.Storyboard == null && disabled.Videos.Length == 0, "no visual preload");
                string movie;
                using (var play = PlayFiles.Open(item, default))
                {
                    movie = play.VideoPath!;
                    Check(play.TakeStoryboardImages() is [{ Length: > 0 }] &&
                        play.Videos is [{ StartMs: 500, EndMs: 1000 }, { StartMs: 1000, EndMs: 1500 }] &&
                        play.Videos[1].Path == movie && File.Exists(movie) && movie.EndsWith(".mp4"),
                        "local and ZIP extension matching, isolation and deduplication");
                }
                Check(File.Exists(movie) == (path != archive), "remove temporary movies only");
            }
        }
        finally { folder.Delete(recursive: true); }
    }
}
