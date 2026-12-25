using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class BmsChecks
{
    private static void Check(bool pass, string label)
    {
        if (!pass) throw new Exception("BMS " + label);
    }

    private const string Chart = """
        #TITLE Test
        #BASE 62
        #BPM 120
        #STOPzz 48
        #BPMzZ 240
        #WAV01 piano.wav
        #WAV0a drum.wav
        #WAV0A upper.wav
        #LNOBJ xx
        #BMP01 a.png
        #BMP02 b.png
        #BMP03 movie.mpg
        #00004:0102
        #00007:0001
        #00104:03
        #00001:0a
        #00001:0A
        #00011:0100xx00
        #00011:0a00
        #00016:0001
        #00102:0.5
        #00109:zz
        #00108:zZ
        #00103:3C
        #00159:0100
        #00259:0001
        #002D8:01
        """;

    public static async Task Run()
    {
        var bytes = Encoding.UTF8.GetBytes(Chart);
        var summary = ChartReader.Read(bytes, ".BML");
        var chart = ChartReader.ReadPlayable(bytes, ".bml");
        Check(summary is { Keys: 7, NoteCount: 3, HoldCount: 2, HasScratch: true, EndTimeMs: 3250 } &&
            chart.Count == 3 && chart.EndMs == 3250, "summary parity");
        var samples = chart.Samples;
        string FileAt(int layer) => samples.Files[samples.Layers[layer - 1].File];
        Check(chart.Lane(0)[0].EndMs == 1000 && FileAt(chart.Lane(0)[0].Sample.Layer) == "drum.wav" &&
            chart.Lane(6)[0] is { StartMs: 2000, EndMs: 3250 } &&
            chart.Lane(5)[0] is { StartMs: 2750, Kind: NoteKind.Mine }, "LNOBJ, overlay, mine, LN across stop");
        Check(samples.Cues.Select(c => FileAt(c.Layer)).SequenceEqual(["drum.wav", "upper.wav", "piano.wav"]) &&
            samples.Cues.Select(c => c.At).SequenceEqual([0d, 0d, 1000d]), "base62, stacked BGM, auto scratch");
        Check(chart.Timing.PeriodAt(2250) == 250 && chart.Timing.NextBar(2000) == 2750 &&
            chart.Timing.ScrollPosition(2000) == chart.Timing.ScrollPosition(2250), "BPM and STOP ordering");
        var visuals = new StoryboardPlayer(chart.Storyboard!);
        Check(visuals.Frame(0).Length == 1 && visuals.Frame(1000).Length == 2 &&
            visuals.Frame(1000)[0].Image != visuals.Frame(0)[0].Image &&
            visuals.Board.Video is { StartMs: 2000 }, "BGA timeline");
        FormatChecks.Replay(chart);
        var filled = ChartReader.ReadPlayable("""
            #BPM 120
            #LNTYPE 2
            #00051:000101
            #00151:0200
            #00115:0001
            """u8, ".bms");
        Check(filled.Keys == 7 && filled.Lane(1)[0] is { StartMs: 667, EndMs: 3000 } &&
            filled.Lane(5)[0].StartMs == 3000, "filled cross-bar LN and 5K");
        FormatChecks.Replay(filled);
        var reverse = ChartReader.ReadPlayable("#BPM 120\n#SCROLL01 -1\n#000SC:0001\n#00114:01"u8, ".bms");
        Check(reverse.Keys == 4 && reverse.Timing.ScrollReversed(1500), "SC reverse");
        var tail = ChartReader.ReadPlayable("#BPM 120\n#WAV01 hit.wav\n#WAV02 end.wav\n#00051:0102"u8, ".bms");
        Check(tail.Samples.Cues is [{ At: 1000 }] && tail.Lane(0)[0].IsHold, "separate end sound");
        var root = Directory.CreateTempSubdirectory("neko-bms-");
        try
        {
            string path = Path.Combine(root.FullName, "set.zip");
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                void Add(string name, string value)
                {
                    using var writer = new StreamWriter(zip.CreateEntry("folder/" + name).Open());
                    writer.Write(value);
                }
                Add("keys.bms", "#BPM 120\n#WAV01 drum.wav\n#00015:0001");
                Add("layer.bme", Chart);
                Add("dp.bms", "#PLAYER 3\n#WAV01 drum.wav\n#00021:01");
                Add("silent.bms", "#00011:01");
                Add("drum.ogg", "a");
                Add("upper.wav", "b");
                Add("piano.wav", "c");
            }
            var scan = await ChartScanner.ScanAsync(path);
            var index = new SongIndex(scan);
            Check(scan.Charts.Count == 4 && index.Charts.Length == 2 &&
                index.Query("BMS 5k", 7, SongShelf.All, SongOrder.Title, new SongHistory(root.FullName)).Single().Charts.Length == 1,
                "archive, filter and DP exclusion");
            var keys = index.Charts.Single(c => c.Metadata.Keys == 5);
            string clock, sample;
            using (var opened = PlayFiles.Open(keys, default))
            {
                clock = opened.AudioPath;
                sample = opened.SamplePaths.Single();
                Check(File.Exists(clock) && sample.EndsWith(".ogg") && File.ReadAllText(sample) == "a",
                    "keysound-only, stem fallback");
            }
            Check(!File.Exists(sample) && !File.Exists(clock), "temporary cleanup");
            var layered = index.Charts.Single(c => c.Metadata.Keys == 7);
            Check(TrackFiles.PreviewSource(keys) != TrackFiles.PreviewSource(layered), "distinct null-audio previews");
            var preview = keys with { Preview = new(path, "folder/upper.wav") };
            var (excerpt, lease) = TrackFiles.OpenPreview(preview, (_, _, _, _, _) => throw new Exception("unneeded mix"), default);
            using (lease) Check(File.ReadAllText(excerpt) == "b", "separate preview");
            Check(!File.Exists(excerpt), "preview cleanup");
            using var files = PlayFiles.Open(layered, default, storyboard: false, mix: (_, _, _, _, _) => { });
            Check(files.MusicRendered && files.Chart.Storyboard == null &&
                files.SamplePaths.Count(p => p.Length > 0) == 2, "only hits enter prepared bank");
            var engine = new FormatChecks.SampleClock();
            await using var audio = new AudioSession(engine);
            var session = new PlaySession(files.Chart, audio, new(files.AudioPath, 0, "", 48000, 0));
            await session.PrepareSoundsAsync(null, null, default, files.SamplePaths, files.MusicRendered);
            await session.StartAsync(false, default);
            session.Tick(1500, 1000, 0, true);
            session.Tick(2500, 1000, 0, false);
            session.Tick(2500, 1000);
            Check(engine.Gains.Count == 1, "no double triggers with a shared hit and BGM sample");
            await session.StopAsync();
            await session.StartAsync(true, default);
            Check(engine.Request!.StartMilliseconds == 1000, "resume origin");
            await session.StopAsync();
            await session.ReleaseSoundsAsync();
        }
        finally { root.Delete(true); }
        Console.WriteLine("PASS: BMS timeline, 4/5/7K, LN, scratch, mine, BGA, ZIP, replay and resume");
    }
}
