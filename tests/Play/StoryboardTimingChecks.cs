using System.Numerics;
using System.Text;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class StoryboardTimingChecks
{
    private static PlayChart Read(string events, bool visuals = true) => ChartReader.ReadPlayable(
        """
        osu file format v14
        [General]
        Mode: 3
        [Difficulty]
        CircleSize: 4
        [HitObjects]
        64,192,500,1,0,0:0:0:0:
        """u8, ".osu", 0, sharedStoryboard: Encoding.UTF8.GetBytes("[Events]\n" + events), readStoryboard: visuals);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Storyboard timing: " + label);
    }

    public static async Task Run()
    {
        Nested();
        Colours();
        Animation();
        Triggers();
        ClipCommands();
        await Transport();
    }

    private static void Nested()
    {
        var board = Read("""
            Sprite,Foreground,Centre,"a",0,0
             L,100,1000000
              F,0,0,300,1
              L,50,2
               MX,0,0,100,0,100
               MY,0,50,100,0,50
              S,0,200,300,1,2
             C,0,100,200,0,255,128,255
            """).Storyboard!;
        var player = new StoryboardPlayer(board);
        Check(board.Start == 100 && board.End == 300000100 && board.OutroEnd == 400 &&
            player.Frame(99).IsEmpty && player.Frame(board.End).IsEmpty, "nested lifetime versus first pass");
        Check(Vector3.Distance(player.Frame(150)[0].Pose.Colour, new Vector3(.735357f, 1, 128 / 255f)) < 1e-6f &&
            player.Frame(250)[0].Pose.Position == new Vector2(0, 50) &&
            player.Frame(350)[0].Pose.Scale.X == 1.5f, "same-depth siblings and partial destination");
        Check(player.Frame(425)[0].Pose.Position == new Vector2(100, 50) &&
            player.Frame(475)[0].Pose.Position == new Vector2(25, 50) &&
            player.Frame(300000075)[0].Pose.Position == new Vector2(100, 50) &&
            player.Frame(175)[0].Pose.Position == new Vector2(25, 0), "carry across parent boundary, seek both ways");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) player.Frame(100 + 17 * i);
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "nested frame allocations");
    }

    private static void Colours()
    {
        var player = new StoryboardPlayer(Read("""
            Sprite,Background,Centre,"square",320,240
             L,0,2
              C,0,0,67,255,255,255,0,0,0
              C,0,67,134,0,0,0,255,255,255
             F,0,0,268,0.2
            Sprite,Overlay,Centre,"tint",320,240
             C,0,0,100,128,60,100,180,255,150
             F,0,0,100,0,1
            """).Storyboard!);
        var tint = player.Frame(50)[1].Pose;
        Check(Vector3.Distance(tint.Colour, new Vector3(.6148336f, .7500459f, .502339f)) < 1e-6f &&
            tint.Alpha == .5f, "linear-light interpolation between non-primary sRGB colours");
        Check(player.Frame(67)[0].Pose.Colour == Vector3.Zero &&
            player.Frame(134)[0].Pose.Colour == Vector3.One &&
            Vector3.Distance(player.Frame(171.333333)[0].Pose.Colour, new Vector3(.6963344f)) < 1e-6f,
            "looping greyscale fade, endpoints and fractional chart time");
    }

    private static void Animation()
    {
        var board = Read("""
            Animation,Video,TopLeft,"star.png",320,240,4,100,0
             S,0,-20000,1000,-1
             F,0,-15000,,0
             F,0,100,500,0,1
             V,0,200,,1,-1
             P,0,300,450,H
            Sprite,Overlay,Centre,"effect.png",320,240
             F,0,-999999,999999,0
             T,HitObjectHit,400,800
              F,0,0,100,1,0
            """).Storyboard!;
        var player = new StoryboardPlayer(board);
        Check(board.Start == 100 && board.OutroEnd == 1000 && player.Frame(99).IsEmpty &&
            board.Images[player.Frame(250)[0].Image] == "star2.png", "hidden preroll preserves animation phase");
        Check(player.Frame(250)[0].Pose is { ReverseOriginX: false, ReverseOriginY: true } &&
            player.Frame(350)[0].Pose is { ReverseOriginX: true, ReverseOriginY: true }, "flip versus signed uniform scale");
    }

    private static void Triggers()
    {
        var player = new StoryboardPlayer(Read("""
            Sprite,Pass,Centre,"a",0,0
             F,0,0,1000,1
            Sprite,Fail,Centre,"b",0,0
             F,0,0,1000,1
            Sprite,Overlay,Centre,"c",0,0
             T,HitSoundDrumClap0,0,500
              L,0,3
               MX,0,0,50,0,100
            Sprite,Foreground,Centre,"d",0,0
             F,0,0,1000,1
             T,HitObjectHit,100,200,1
              S,0,0,500,2
             T,HitObjectHit,200,300,1
              R,0,0,500,1
            """).Storyboard!);
        player.SetPassing(180, false);
        player.Hit(100, new(8, 1, 3, 50) { SampleIndex = 2 }, default);
        player.Hit(200, new(8, 1, 3, 50), default);
        var early = player.Frame(150);
        Check(early.Length == 2 && early[0].Layer == StoryLayer.Pass && early[1].Pose.Scale.X == 2,
            "future state and explicit default sample filter");
        var later = player.Frame(275);
        Check(later.Length == 3 && later[0].Layer == StoryLayer.Fail &&
            later[1].Pose is { Scale.X: 1, Rotation: 1 } && later[2].Pose.Position.X == 50 &&
            player.Frame(350).Length == 2, "shared endpoint, grouped cancellation and triggered loop expiry");
        player.Reset();
        Check(player.Frame(275).Length == 2, "active effect reset");
    }

    private static void ClipCommands()
    {
        var board = Read("""
            0,0,"art.jpg",20,-10
            Video,-500,"first.mp4",10,20
             F,0,100,300,0,1
             S,0,0,,2
             L,0,2
              MX,0,0,150,-75,75
             P,0,200,250,V
             T,HitObjectHit,150,250
              C,0,0,200,255,0,0,255,255,0
            Video,400,"second.mp4"
            """).Storyboard!;
        Check(board.Images.Length == 0 && double.IsPositiveInfinity(board.Start) &&
            board.BackgroundOffset == new Vector2(20, -10) && board.Videos[0].AbsoluteSize &&
            board.Videos[0].EndMs == 400, "background offset and video-only script");
        var player = new StoryboardPlayer(board);
        player.Hit(150, default, default);
        player.Frame(200);
        var pose = player.VideoPose(board.Videos[0], 200);
        Check(pose is { Alpha: .5f, Scale.X: 2, Scale.Y: -2 } && Math.Abs(pose.Colour.Y - .537099f) < 1e-6f &&
            Vector2.Distance(pose.Position, new Vector2(-25, 20)) < 1e-4f,
            $"video clock, loops, tint and trigger {pose.Position} {pose.Scale} {pose.Colour} {pose.Alpha}");
        Check(player.VideoPose(board.Videos[1], 400) is { Alpha: 1, Scale.Y: 1, Colour.Y: 1, Position.Y: 0 },
            "no transform leak on cut");
        var single = new StoryboardPlayer(Read("Video,100,\"clip.mp4\"").Storyboard!);
        var clip = single.Board.Videos[0];
        Check(single.VideoPose(clip, 350, 2000).Alpha == .5f && single.VideoPose(clip, 800, 2000).Alpha == 1 &&
            single.VideoPose(clip, 1850, 2000).Alpha == .5f, "default clip fade in/out");
        var custom = new StoryboardPlayer(Read("Video,100,\"clip.mp4\"\n F,0,100,2100,0.75").Storyboard!);
        Check(custom.VideoPose(custom.Board.Videos[0], 350, 2000).Alpha == .75f, "explicit fade takes priority");
    }

    private static async Task Transport()
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var chart = Read("""
            Animation,Foreground,Centre,"a",320,240,3,20
             F,0,-12000,2400,1
            """);
        var session = new PlaySession(chart, audio, new("test", 0, "", 48000, 0),
            new ManiaModSet([ManiaModId.Cinema]), plan: new(GlobalMs: 100, VisualMs: 50));
        await session.StartAsync(false, default);
        Check(clock.Request!.LeadInMilliseconds == 11850 && session.DisplayTimeMs == -12000 && session.CountdownMs == 0,
            "long visual lead and offsets");
        session.Tick(14399, 1000);
        Check(!session.Finished, "cinema keeps the authored outro");
        session.Tick(14400, 1000);
        Check(session.Finished, "cinema reaches visual end");
        await session.StopAsync();
        var normal = new PlaySession(chart, audio, new("test", 0, "", 48000, 0),
            plan: new(GlobalMs: 100, VisualMs: 50));
        await normal.StartAsync(false, default);
        normal.Tick(clock.At(600), 1000, 0, true);
        normal.Tick(clock.At(1049), 1000);
        Check(!normal.Finished, "last judgement has time to show");
        normal.Tick(clock.At(1050), 1000);
        Check(normal.Finished, "ordinary results ignore silent visual outro and account for song offset");
        await normal.StopAsync();
        var stray = Read("Sample,60000,0,\"late.wav\"", visuals: false);
        var delayed = new PlaySession(stray, audio, new("test", 0, "", 48000, 0),
            plan: new(SongMs: -1000));
        await delayed.StartAsync(false, default);
        delayed.Tick(clock.At(-500), 1000, 0, true);
        delayed.Tick(clock.At(400), 1000);
        Check(delayed.Finished, "long music and stray cues cannot delay ordinary results beyond 900 ms");
        await delayed.StopAsync();
        var samples = Read("Sample,-3000,0,\"start.wav\"\nSample,2000,0,\"end.wav\"", visuals: false);
        var soundOnly = new PlaySession(samples, audio, new("test", 0, "", 48000, 0),
            new ManiaModSet([ManiaModId.DoubleTime]));
        await soundOnly.StartAsync(false, default);
        Check(clock.Request!.LeadInMilliseconds == 2000, "sample-only lead scales at DT");
        soundOnly.Tick(3400, 1000);
        Check(!soundOnly.Finished, "late cue survives disabled visuals");
        soundOnly.Tick(4000, 1000);
        Check(soundOnly.Finished, "late cue tail ends");
        await soundOnly.StopAsync();
    }
}
