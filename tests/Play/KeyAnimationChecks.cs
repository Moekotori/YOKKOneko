using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class KeyAnimationChecks
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("SWBGA " + detail);
    }

    public static async Task Run()
    {
        var chart = ChartReader.ReadPlayable("""
            #BPM 120
            #POORBGA 2
            #BMP00 zero.png
            #BMP01 one.png
            #BGA02 01 0 0 60 30 150 40
            #SWBGA01 100:0:11:1:255,255,255,255 0001
            #SWBGA02 25:200:12:0:180,0,0,0 0102
            #SWBGA03 0:50:12:1:255,0,0,0 03
            #000A5:0001
            #000A5:0002
            #000A5:03
            #00111:01
            """u8, ".bms");
        var player = new StoryboardPlayer(chart.Storyboard!);
        string? At(double ms)
        {
            player.Publish();
            var cues = player.DrawBga(ms);
            return cues.IsEmpty ? null : player.Board.Images[cues[^1].Image];
        }
        player.Key(new(500, 0, true));
        player.Key(new(600, 0, false));
        Check(At(700) == null, "no early trigger");
        player.Key(new(1000, 0, true));
        Check(At(999) == null && At(1000) == "zero.png" && At(1100) == "one.png" && At(1200) == "zero.png",
            "BMP00 is a real frame, loop by chart time");
        player.Key(new(1210, 1, true));
        player.Key(new(1211, 1, false));
        Check(At(1212) == "one.png" && player.DrawBga(1300) is
            [{ Plane: BgaPlane.Key, Region: { Left: 150 }, ColourKey: 0, Opacity: 180 }] &&
            At(1409) == "one.png" && At(1410) == null, "latest input and non-looping timed crop");
        player.Key(new(1500, 0, false));
        player.Key(new(1600, 0, true));
        player.Key(new(1650, 0, false) { RegripCode = 1 });
        Check(At(1649) == "zero.png" && At(1650) == null, "resume without held key");

        var dp = ChartReader.ReadPlayable("""
            #PLAYER 3
            #BMP01 disc.png
            #SWBGA01 50:0:26:1:255,0,0,0 01
            #000A5:01
            #00126:01
            #00211:01
            """u8, ".bme");
        var scratch = new StoryboardPlayer(dp.Storyboard!);
        scratch.Key(new(2000, 15, true));
        Check(scratch.Frame(2000).Length == 1, "second turntable");
        scratch.Key(new(2050, 15, false));
        Check(scratch.Frame(2050).IsEmpty, "release on right deck");
        var mirror = ManiaBeatmapModTransformer.Apply(chart, new([ManiaModId.Mirror]));
        var reflected = new StoryboardPlayer(mirror.Storyboard!);
        reflected.Key(new(1040, 3, true));
        Check(reflected.Frame(1040).Length == 1, "mirror follows the played lane");
        var replay = new PlayReplay(ChartFormat.Bms, "swbga", "", 4, JudgementProfile.Default,
            ManiaModSet.Empty, [new(1100, 2, true), new(1460, 2, false)], local: true, laneMap: [2, 0, 1, 3]);
        await using var audio = new AudioSession(new Clock());
        var watch = new PlaySession(chart, audio, new("track", 0, "", 48000, 0), replay: replay);
        foreach (int ms in new[] { 1500, 1200, 1090, 1459 })
        {
            await watch.SeekReplayAsync(ms, default);
            Check(watch.Storyboard!.Frame(ms).Length == (ms is 1200 or 1459 ? 1 : 0), "shuffled replay seek " + ms);
            await watch.StopAsync();
        }
    }
}
