using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class BmsonChecks
{
    private const string Data = """
        {"version":"1.0.0","info":{"title":"Decks","artist":"Unit","subartists":["Mapper"],
          "mode_hint":"beat-14k","level":11,"chart_name":"Extra","init_bpm":120,"resolution":240,
          "ln_type":3,"judge_rank":75,"preview_music":"demo.ogg","back_image":"art.png"},
         "lines":[{"y":0},{"y":720}],"bpm_events":[{"y":240,"bpm":240}],
         "stop_events":[{"y":240,"duration":120},{"y":240,"duration":120}],
         "scroll_events":[{"y":480,"rate":-1}],
         "sound_channels":[
           {"name":"stem.wav","notes":[{"x":0,"y":480,"c":false},{"x":1,"y":240,"c":true},
             {"x":9,"y":240,"c":true},{"x":0,"y":0},{"x":8,"y":0}]},
           {"name":"extra.ogg","notes":[{"x":1,"y":240}]},
           {"name":"spin.wav","notes":[{"x":16,"y":0,"l":480}]}],
         "mine_channels":[{"name":"mine.wav","notes":[{"x":2,"y":720,"damage":10}]}],
         "key_channels":[{"name":"empty.wav","notes":[{"x":16,"y":720}]}],
         "bga":{"bga_header":[{"id":1,"name":"a.mp4"},{"id":2,"name":"b.mp4"},{"id":3,"name":"art.png"}],
           "bga_events":[{"y":480,"id":3},{"y":0,"id":1},{"y":240,"id":2},{"y":720,"id":1}],
           "layer_events":[{"y":0,"id":2},{"y":480,"id":99}],
           "poor_events":[{"y":240,"id":3}]}}
        """;

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("BMSON " + detail);
    }

    public static async Task Run()
    {
        var bytes = Encoding.UTF8.GetBytes(Data);
        var meta = ChartReader.Read(bytes, ".BMSON");
        Check(meta is { Title: "Decks", Keys: 14, LaneCount: 16, NoteCount: 5, HoldCount: 1, ScratchCount: 2,
            ScratchHolds: 1, EndTimeMs: 1250, Difficulty: "Extra", PreviewName: "demo.ogg", BmsRank: 2 }, "summary");
        var chart = ChartReader.ReadPlayable(bytes, ".bmson");
        var samples = chart.Samples;
        Check(chart.HoldMode == BmsHoldMode.HellCharge && chart.Lane(15)[0].EndMs == 1000 &&
            chart.Lane(2)[0].MineDamage == 20 && samples.KeyChanges is [{ Lane: 15, At: 1250 }] &&
            chart.ScrollProfile.HasSv && chart.Timing.NextBar(0) == 1250 &&
            chart.Timing.ScrollPosition(500) == 500 && chart.Timing.ScrollPosition(750) == 500 &&
            chart.Timing.ScrollPosition(1000) == 1000 && chart.Timing.ScrollPosition(1250) == 500,
            "DP, STOP, bar lines, mine and scroll");
        int first = chart.Lane(1)[0].Sample.Layer;
        var layer = samples.Layers[first - 1];
        Check(layer.Next > 0 && samples.Layers[layer.Next - 1].Slice == samples.Layers[chart.Lane(8)[0].Sample.Layer - 1].Slice &&
            samples.Slices is [{ StartMs: 0, EndMs: 500 }, { StartMs: 500, EndMs: 1000 }, { StartMs: 0 }] &&
            samples.Cues is [{ At: 1000 }], "fused channels, shared chord, restart and BGM priority");
        Check(chart.Storyboard!.Videos is [{ StartMs: 0, EndMs: 500 }, { Foreground: true, EndMs: 1000 },
            { StartMs: 500, EndMs: 1000 }, { StartMs: 1250 }] &&
            new StoryboardPlayer(chart.Storyboard).Frame(1250).Length == 0, "independent video layers and image cut");
        var player = new StoryboardPlayer(chart.Storyboard);
        player.Miss(550);
        Check(player.Frame(550).Length == 1 && player.Frame(920).Length == 0, "poor image is temporary");
        var auto = ChartReader.ReadPlayable(bytes, ".bmson", 0, readStoryboard: false, autoScratch: true);
        Check(auto is { Keys: 14, Count: 3, Storyboard: null } && auto.Samples.Cues.Length == 3, "auto discs");
        var five = ChartReader.ReadPlayable("""
            {"info":{"mode_hint":"beat-5k","init_bpm":100},"sound_channels":[
              {"name":"key.wav","notes":[{"x":8,"y":0},{"x":5,"y":240,"l":120}]}]}
            """u8, ".bmson");
        Check(five.Keys == 6 && five.Lane(0).Length == 1 && five.Lane(5)[0].EndMs == 900, "5K scratch slot");
        var pop = ChartReader.ReadPlayable("""
            {"info":{"mode_hint":"popn-9k"},"sound_channels":[
              {"name":"key.wav","notes":[{"x":8,"y":0},{"x":9,"y":240}]}]}
            """u8, ".bmson");
        Check(pop.Keys == 9 && !pop.Bms.HasScratch && pop.Lane(7).Length == 1 && pop.Lane(8).Length == 1,
            "popn-9k keeps the eighth button");
        FormatChecks.Replay(pop);
        FormatChecks.Replay(chart);
        var root = Directory.CreateTempSubdirectory("neko-bmson-");
        try
        {
            string path = Path.Combine(root.FullName, "test.zip");
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                foreach (string name in new[] { "map.BMSON", "stem.wav", "extra.ogg", "spin.wav", "a.mp4", "b.mp4", "demo.ogg" })
                {
                    using var member = zip.CreateEntry("set/" + name).Open();
                    member.Write(name == "map.BMSON" ? bytes : [1, 2]);
                }
            }
            var scan = await ChartScanner.ScanAsync(path);
            var indexed = new SongIndex(scan).Charts.Single();
            Check(indexed.FormatName == "BMSON" && indexed.Preview?.Entry == "set/demo.ogg", "ZIP and preview");
            string[] movies;
            using (var files = PlayFiles.Open(indexed, default, mix: (_, _, _, _, _) => { }))
            {
                movies = files.Videos.Select(v => v.Path).ToArray();
                Check(movies.Length == 4 && movies.Distinct().Count() == 2 && movies.All(File.Exists) &&
                    files.SamplePaths.Count(File.Exists) == 3, "reuse video files, keep layered keysounds");
                var engine = new FormatChecks.SampleClock();
                await using var audio = new AudioSession(engine);
                var session = new PlaySession(files.Chart, audio, new(files.AudioPath, 0, "", 48000, 0));
                await session.PrepareSoundsAsync(null, null, default, files.SamplePaths, files.MusicRendered);
                Check(engine.Prepared == 2 && engine.Slices.Length == 2, "only gameplay pieces enter the bank");
                for (int pass = 1; pass <= 2; pass++)
                {
                    await session.StartAsync(false, default);
                    session.Tick(engine.At(0), 1000, 0, true);
                    session.Tick(engine.At(500), 1000, 1, true);
                    session.Tick(engine.At(500), 1000, 8, true);
                    Check(engine.Gains.Count == pass * 3, "one chord slice, two layers and retrigger on retry");
                    await session.StopAsync();
                }
                await session.ReleaseSoundsAsync();
            }
            Check(!movies.Any(File.Exists), "temporary clips released");
        }
        finally { root.Delete(true); }
        Console.WriteLine("PASS: BMSON timing, BGA, slices, layered hits, SP/DP, ZIP and replay");
    }
}
