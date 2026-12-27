using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class StoryboardChecks
{
    private const string Map = """
        osu file format v14
        [General]
        Mode: 3
        AudioFilename: sound.ogg
        AudioLeadIn: 2300
        WidescreenStoryboard: 1
        [Metadata]
        Artist: Unit
        Title: Stars
        Creator: Team
        Version: Light
        BeatmapID: 129
        BeatmapSetID: 43
        [Difficulty]
        CircleSize: 4
        [Events]
        0,0,"sb/bg,main.png",0,0
        Sprite,Foreground,TopLeft,"sb\dot.png",50,60
         F,0,0,1000,1
         M,0,0,1000,0,100,400,200
         MX,0,700,800,300,320
         S,0,0,,2
         V,0,0,,1,3
         R,0,0,1000,0,3
         C,0,0,1000,255,0,0,0,0,255
         P,0,200,600,H
         P,0,200,600,V
         P,0,0,,A
         T,HitSoundSoftClap3,400,600,1
          F,0,0,200,1,0
        Sprite,Pass,Centre,"sb/dot.png",0,0
         F,0,0,1000,1
        Sprite,Fail,Centre,"sb/dot.png",0,0
         F,0,0,1000,1
        Sample,100,Pass,"sb\chime.wav",45
        5,100,1,"sb\chime.wav",20
        [TimingPoints]
        0,500,4,2,3,70,1,0
        [HitObjects]
        64,192,500,1,8,0:0:0:0:
        """;

    private const string Shared = """
        [General]
        UseSkinSprites: 1
        [Variables]
        $file=sb/bg,main.png
        $duration=0,1000
        [Events]
        1,-250,"sb/movie.mp4"
        Video,600,"sb/other.mp4"
        1,1000,"sb/movie.mp4"
        4,0,1,"$file",320,240
        _F,0,$duration,1
        _L,0,3
        __MX,0,10,110,0,100
        __MY,0,60,110,0,50
        6,4,9,"sb\frame.png",320,240,3,100,LoopOnce
         F,0,0,1000,1
         R,0,0,100,0,1,0
         T,Failing,0,900
          S,0,0,100,1,2
        Sample,200,3,"sb/chime.wav",35
        Sprite,Foreground,TopLeft,"../illegal.png",0,0
         F,0,1200,1300,1
         M,0,0,100,nan,2
        Sprite,Foreground,Centre,"missing.png",0,0
         F,0,1300,1400,1
        """;

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("Storyboard " + label);
    }

    private static void Values(Storyboard board)
    {
        Check(board is { Widescreen: true, UseSkinSprites: true, Sprites.Length: 7, TriggerCount: 2, SkippedLines: 1 } &&
            board.Images[board.BackgroundImage] == "sb/bg,main.png", "layers, variables, malformed command isolation");
        var view = new StoryboardPlayer(board);
        var frame = view.Frame(500);
        Check(frame.Length == 4 && frame[0].Layer == StoryLayer.Background && frame[1].Layer == StoryLayer.Pass &&
            frame[2].Layer == StoryLayer.Foreground && frame[3].Layer == StoryLayer.Overlay, "draw order");
        var pose = frame[2].Pose;
        Check(pose.Position == new System.Numerics.Vector2(200, 150) && pose.Rotation == 1.5f &&
            Math.Abs(pose.Colour.X - .735357f) < 1e-6f && pose.Colour.Z == pose.Colour.X && pose.Additive &&
            pose.Scale.X == -2 && pose.Scale.Y == -6, "move, rotate, colour, additive, vector scale and flips");
        Check(board.Images[frame[3].Image] == "sb/frame2.png" && frame[3].Origin.X == 1 && frame[3].Origin.Y == 1,
            "animation naming, LoopOnce and origin");
        Check(view.Frame(750)[2].Pose is { Position.X: 310, Position.Y: 175, Scale.X: 2, Scale.Y: 6 },
            "axis override and parameter expiry");
        Check(view.Frame(150)[0].Pose is { Position.X: 40, Position.Y: 50 } && view.Frame(150)[3].Pose.Rotation == .5f &&
            view.Frame(310)[0].Pose.Position.X == 100, "nonzero loop start, staggered properties, shorthand and seeks");
        view.Publish();
        view.Hit(500, new(8, 1, 2, 50) { SampleIndex = 3 }, default);
        view.SetPassing(550, false);
        view.AdvancePublished(600);
        Check(view.DrawPublished(600)[1].Layer == StoryLayer.Pass && view.DrawPublished(600)[2].Pose.Alpha == 1,
            "later audio/input events cannot change the published frame");
        Check(view.Frame(600)[1].Layer == StoryLayer.Fail && view.Frame(600)[2].Pose.Alpha == .5f &&
              view.Frame(600)[3].Pose.Scale.X == 1.5f, "hitsound and failing triggers");
        view.Reset();
        for (int i = 0; i < 600; i++)
        {
            view.SetPassing(i, i % 2 == 0);
            view.Publish();
            view.AdvancePublished(i);
        }
        Check(view.HasSignals && view.DroppedSignals == 0 && view.DrawPublished(600)[1].Layer == StoryLayer.Fail,
            "hidden frames drain triggers and retain the latest layer");
        view.Reset();
        Check(view.Frame(600)[2].Pose.Alpha == 1 && view.Frame(600)[1].Layer == StoryLayer.Pass &&
            view.Frame(1000).Length == 0 && view.Frame(-1).Length == 0, "restart and exclusive end");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) view.Frame(i * 9);
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "frame allocations");
    }

    private static void Easing()
    {
        var text = new StringBuilder();
        for (int i = 0; i <= 35; i++)
            text.AppendLine($"Sprite,Background,Centre,\"p\",0,0\n MX,{i},0,100,0,1\n F,0,0,110,1");
        var chart = ChartReader.ReadMania(Encoding.UTF8.GetBytes(Map.Replace("[Events]", "[Events]\n" + text)));
        var view = new StoryboardPlayer(chart.Storyboard!);
        for (int i = 0; i <= 35; i++)
        {
            Check(view.Frame(0)[i].Pose.Position.X == 0 && float.IsFinite(view.Frame(50)[i].Pose.Position.X) &&
                view.Frame(100)[i].Pose.Position.X == 1, "easing " + i);
        }
        Check(view.Frame(50)[1].Pose.Position.X == .75f && view.Frame(50)[2].Pose.Position.X == .25f &&
            view.Frame(50)[7].Pose.Position.X == .875f, "in/out directions");
        Check(Math.Abs(view.Frame(25)[17].Pose.Position.X - .14644661) < 1e-6 &&
            view.Frame(50)[35].Pose.Position.X == 1 - 1f / 2048, "sine in/out and framework OutPow10");
    }

    private static void TriggerWindows()
    {
        string text = Map[..Map.IndexOf("[Events]", StringComparison.Ordinal)] + """
            [Events]
            Animation,Overlay,Centre,"fx.png",320,240,3,40,LoopForever
             T,HitSoundNormalFinish1,100,175,1
              F,0,0,300,1,0
             T,HitObjectHit,200,210,1
              F,0,0,,0
             T,Passing,300,400,2
              F,0,0,200,1,0

            """ + Map[Map.IndexOf("[TimingPoints]", StringComparison.Ordinal)..];
        var board = ChartReader.ReadMania(Encoding.UTF8.GetBytes(text)).Storyboard!;
        var view = new StoryboardPlayer(board);
        view.Hit(99, new(4, 1, 1, 50) { SampleIndex = 1 }, default);
        view.Hit(100, new(4, 1, 1, 50) { SampleIndex = 1 }, default);
        view.Hit(200, default, default);
        Check(view.Frame(99).Length == 0 && board.Images[view.Frame(150)[0].Image] == "fx1.png" &&
            view.Frame(200).Length == 0, "trigger window, queued future hit and group reset");
        view.SetPassing(300, false);
        view.SetPassing(350, true);
        Check(board.Images[view.Frame(520)[0].Image] == "fx1.png" && view.Frame(550).Length == 0,
            "pass transition, LoopForever and trigger expiry");
        view.Reset();
        view.Hit(175, new(4, 1, 1, 50) { SampleIndex = 1 }, default);
        Check(view.Frame(175).Length == 1 && view.Frame(500).Length == 0, "inclusive trigger end and reset");
        var old = ChartReader.ReadMania(Encoding.UTF8.GetBytes(text.Replace("v14", "v4")));
        Check(old.Storyboard!.Sprites[0].Start == 124 && old.Lane(0)[0].StartMs == 524, "legacy time offset");
    }

    private sealed class Clip : IVideoDecoder
    {
        public int Width => 1;
        public int Height => 1;
        public bool BottomUp => false;
        private int frame;
        public bool Seek(double ms) => (frame = (int)(ms / 100)) < 15;
        public bool Read(byte[] pixels, out double timeMs, out double durationMs)
        {
            timeMs = frame * 100;
            durationMs = 100;
            if (frame >= 15) return false;
            pixels[0] = (byte)frame++;
            return true;
        }
        public void Dispose() { }
    }

    private static void Video()
    {
        using var queue = new VideoFrames(() => new Clip());
        void Expect(double at, int expected) =>
            Check(SpinWait.SpinUntil(() => queue.Present(at, out var frame) &&
                frame?.Pixels[0] == expected, 1000), "video frame " + expected);
        Check(!queue.Present(-10, out _), "no video before the offset");
        Expect(10, 0);
        Check(queue.Present(55, out var same) && same == null, "hold without reupload");
        Expect(125, 1);
        Expect(1040, 10);
        Check(!queue.Present(2100, out _), "past video end");
        Expect(20, 0);
        Check(queue.Error == null, "seek beyond EOF and retry");
        using var sequence = new VideoSequence([new("one", 0, 300), new("two", 300, 700),
            new("bad", 800, 1200), new("again", 1200)], p => p == "bad" ? throw new IOException() : new Clip());
        void At(double at, int expected) => Check(SpinWait.SpinUntil(() =>
            sequence.Present(at, out var frame) && frame?.Pixels[0] == expected, 1000), "clip at " + at);
        At(105, 1);
        At(300, 0);
        At(550, 2);
        Check(!sequence.Present(700, out _) && !sequence.Present(850, out _), "gap and damaged clip");
        At(1300, 1);
        At(350, 0);
        At(0, 0);
    }

    public static async Task Run(string[] samples)
    {
        var root = Directory.CreateTempSubdirectory("neko-story-");
        try
        {
            var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aY7sAAAAASUVORK5CYII=");
            var map = root.CreateSubdirectory("set");
            var items = new Dictionary<string, byte[]>
            {
                ["Unit - Stars (Team) [Light].osu"] = Encoding.UTF8.GetBytes(Map),
                ["Unit - Stars (Team).osb"] = Encoding.UTF8.GetBytes(Shared),
                ["other.osb"] = Encoding.UTF8.GetBytes("[Events]\nSprite,Pass,Centre,\"alternate.png\",0,0\n F,0,0,100,1"),
                ["sound.ogg"] = [1], ["sb/chime.wav"] = [2], ["sb/bg,main.png"] = png,
                ["sb/dot.png"] = png, ["sb/frame0.png"] = png, ["sb/frame1.png"] = png, ["sb/frame2.png"] = png,
                ["sb/movie.mp4"] = [1, 2, 3],
                ["sb/other.mp4"] = [4, 5],
                ["missing.png"] = [0, 1, 2]
            };
            map.CreateSubdirectory("sb");
            foreach (var (name, bytes) in items) File.WriteAllBytes(Path.Combine(map.FullName, name), bytes);
            File.WriteAllBytes(Path.Combine(root.FullName, "illegal.png"), png);
            string package = Path.Combine(root.FullName, "mixed.zip");
            using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
            {
                using var member = zip.CreateEntry("chart.osz").Open();
                using var inner = new ZipArchive(member, ZipArchiveMode.Create);
                foreach (var (name, bytes) in items)
                {
                    using var output = inner.CreateEntry("set/" + name.ToUpperInvariant()).Open();
                    output.Write(bytes);
                }
                using var wrong = inner.CreateEntry("illegal.png").Open();
                wrong.Write(png);
            }
            foreach (string path in new[] { map.FullName, Path.Combine(map.FullName, "Unit - Stars (Team).osb"), package })
            {
                var scan = await ChartScanner.ScanAsync(path);
                var index = new SongIndex(scan);
                var item = index.Charts.Single();
                int Search(string query) => index.Query(query, 0, SongShelf.All, SongOrder.Title,
                    new SongHistory(root.FullName)).Length;
                Check(Search("id=129 set=43 4k") == 1 && Search("osu.ppy.sh/beatmapsets/43#mania/129") == 1 &&
                    Search("https://osu.ppy.sh/beatmapsets/43#mania/123") == 0 &&
                    Search("https://osu.ppy.sh/s/43 129 bpm>=120 cs=4 keys!=7") == 1 &&
                    Search("key=4") == 1 && Search("key=7") == 0 &&
                    Search("od>5") == 0 && Search("stars<4") == 0, "beatmap links and numeric search");
                Check(Search("storyboard=yes video=yes") == 1 && Search("sb=no") == 0, "shared movie and storyboard search");
                Check(PlayFiles.ReadNotes(item, default).Storyboard == null, "lightweight preview");
                using var disabled = PlayFiles.Open(item, default, storyboard: false);
                Check(disabled.Chart.Storyboard == null && disabled.VideoPath == null && disabled.Chart.Count == 1 &&
                    disabled.Chart.Samples.Cues.Length == 3 && disabled.TakeStoryboardImages().Length == 0 &&
                    disabled.SamplePaths.Count(File.Exists) == 1, "disabled visuals preserve shared audio");
                using var movie = PlayFiles.Open(item, default, storyboard: false, video: true);
                Check(movie.Chart.Storyboard is { Sprites.Length: 0, Videos.Length: 3 } && movie.Videos.Length == 3 &&
                    movie.TakeStoryboardImages().Length == 0 && movie.Chart.Samples.Cues.Length == 3, "video without sprites");
                using var stills = PlayFiles.Open(item, default, video: false);
                Check(stills.Chart.Storyboard is { Sprites.Length: 7, Videos.Length: 0 } && stills.VideoPath == null &&
                    stills.Chart.Samples.Cues.Length == 3, "sprites without video");
                using var files = PlayFiles.Open(item, default);
                var board = files.Chart.Storyboard!;
                Check(board.Videos is [{ StartMs: -250, EndMs: 600 }, { StartMs: 600, EndMs: 1000 }, { StartMs: 1000 }] &&
                    files.Videos.Length == 3 && files.VideoPath != null &&
                    File.ReadAllBytes(files.VideoPath).SequenceEqual(new byte[] { 1, 2, 3 }), "relative video source");
                Values(board);
                var data = files.TakeStoryboardImages();
                Check(data.Count(x => x != null) == 5 && files.TakeStoryboardImages().Length == 0 &&
                    data[Array.IndexOf(board.Images, "../illegal.png")] == null, "asset isolation and handoff");
                Check(files.Chart.Samples.Cues.Length == 3 && files.SamplePaths.Any(File.Exists), "sample resources");
                await Round(files);
            }
            var alternate = await ChartScanner.ScanAsync(Path.Combine(map.FullName, "other.osb"));
            using (var files = PlayFiles.Open(alternate.Charts.Single(), default))
                Check(files.Chart.Storyboard!.Images.Contains("alternate.png"), "explicit .osb selection");
            Easing();
            TriggerWindows();
            await StoryboardTimingChecks.Run();
            await VisualFilterChecks.Run();
            Video();
            Console.WriteLine("Storyboard transforms, triggers, local/OSZ assets, samples and clock checks passed");
        }
        finally { root.Delete(recursive: true); }

        foreach (string path in samples)
        {
            var scan = await ChartScanner.ScanAsync(path);
            var selected = scan.Charts.First(PlayFiles.Supported);
            using var play = PlayFiles.Open(selected, default);
            var board = play.Chart.Storyboard ?? throw new Exception("No storyboard loaded");
            var view = new StoryboardPlayer(board);
            var images = play.TakeStoryboardImages();
            int visible = 0;
            for (int i = 1; i <= 32; i++)
                visible = Math.Max(visible, view.Frame(play.Chart.EndMs * (i / 33d)).Length);
            Console.WriteLine($"{selected.Metadata.Title} {play.Chart.Keys}K sprites={board.Sprites.Length} " +
                $"triggers={board.TriggerCount} images={images.Count(x => x != null)}/{images.Length} " +
                $"skipped={board.SkippedLines} visible={visible}");
            Check(visible > 0 && images.Any(x => x != null), "real storyboard");
        }
    }

    private static async Task Round(PlayFiles files)
    {
        var engine = new FormatChecks.SampleClock();
        await using var audio = new AudioSession(engine);
        var session = new PlaySession(files.Chart, audio, new(files.AudioPath, 0, "", 48000, 0),
            new ManiaModSet([ManiaModId.Mirror]));
        await session.PrepareSoundsAsync(null, null, default, files.SamplePaths);
        await session.StartAsync(false, default);
        Check(engine.Request!.LeadInMilliseconds == 1800 && session.CountdownMs == 0,
            "authored lead is relative to the first object and does not show digits");
        session.Tick(2300, 1000, 3, true);
        session.Tick(2400, 1000);
        var player = session.Storyboard!;
        Check(session.DisplayTimeMs == 600 && player.Frame(session.DisplayTimeMs)[2].Pose.Alpha == .5f &&
            engine.Gains.SequenceEqual([.45, .35]), "mirror, lead-in, inherited sample bank, pass-only audio");
        await session.StopAsync();
        await session.StartAsync(true, default);
        session.Tick(1000, 1000);
        Check(session.DisplayTimeMs == 600 && player.Frame(session.DisplayTimeMs)[2].Pose.Alpha == .5f,
            "frozen during regrip");
        session.Tick(1550, 1000);
        Check(engine.Gains.Count == 2 && session.DisplayTimeMs == 650, "resume without duplicate audio");
        await session.StopAsync();
        await session.StartAsync(false, default);
        session.Tick(2400, 1000);
        Check(engine.Gains.Count == 4 && player.Frame(session.DisplayTimeMs)[2].Pose.Alpha == 1, "retry");
        await session.StopAsync();
        await session.ReleaseSoundsAsync();
    }
}
