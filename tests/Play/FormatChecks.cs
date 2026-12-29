using System.IO.Compression;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class FormatChecks
{
    private const string Malody = """
        {
          "meta":{"mode":0,"id":"local-edit","mode_ext":{"column":4},"song":{"title":"Title","titleorg":"标题","artist":"Test"},
                  "version":"Normal","creator":"猫","background":"art.png","preview":2500},
          "time":[{"beat":[4,0,1],"bpm":240},{"beat":[0,0,1],"bpm":120}],
          "effect":[{"beat":[2,0,1],"scroll":0.5},{"beat":[5,0,1],"sv":-1}],
          "note":[
            {"beat":[2,0,1],"type":1,"sound":"fx.wav","vol":25,"offset":50},
            {"beat":[1,1,2],"column":0,"sound":"fx.wav","vol":80},
            {"beat":[3,1,2],"column":3,"endbeat":[5,1,2]},
            {"beat":[1,0,1],"type":1,"sound":"music.ogg","offset":100}]
        }
        """;
    private const string Quaver = """
        Mode: Keys7
        Title: "Test: #7"
        Artist: 'It''s a test'
        DifficultyName: Seven
        AudioFile: music.ogg
        BackgroundFile: art.png
        SongPreviewTime: 333
        TimingPoints: [{Bpm: 120}]
        CustomAudioSamples:
        - Path: fx.wav
        SoundEffects: [{StartTime: 100, Sample: 1, Volume: 25}]
        HitObjects:
        - Lane: 7
          StartTime: 150
          HitSound: Whistle, Clap
          KeySounds:
          - Sample: 1
            Volume: 80
        - {StartTime: 500, EndTime: 1000, Lane: 2}
        - {Lane: 1, Type: Mine, StartTime: 650}
        """;
    private const string Sm = """
        #TITLE:Time\: Test\; Mix;#ARTIST:Composer;#MUSIC:music.ogg;#BACKGROUND:art.png;
        #BPMS:0=120,4=240;
        #OFFSET:-0.125;#SAMPLESTART:0:02.500;
        #STOPS:2=0.500;#DELAYS:2=0.250;
        #NOTES:pump-single::Hard:8:0:10000;
        #NOTES:dance-single:Mapper:Hard:10:0,0,0,0,0:
        1000 // comments can even contain , ; and #NOTES:
        0200
        0010
        0300,
        0001
        0000
        0000
        0000;
        #NOTES:kb7-single:Other:Challenge:15:0:
        0000001
        1000000;
        """;
    private const string Ssc = """
        #VERSION:0.83;
        #TITLE:Split;#ARTIST:Tester;#BACKGROUND:art.png;
        #MUSIC:music.ogg;#OFFSET:-0.125;#BPMS:0=120;#STOPS:1=0.5;
        #NOTEDATA:;#STEPSTYPE:dance-single;#DIFFICULTY:Easy;#METER:2;
        #NOTES:
        1000
        0100
        0010
        0001;
        #NOTEDATA:;#STEPSTYPE:kb7-single;#CHARTNAME:Seven;#CREDIT:猫;
        #MUSIC:other.ogg;#OFFSET:-0.250;#BPMS:0=240;
        #WARPS:2=2;#FAKES:5=1;#SCROLLS:4=-1,6=1;
        #KEYSOUNDS:fx.wav;
        #NOTES2:
        1000000
        0200000
        0010000
        0001000
        ,
        0300100
        0000010
        0000001[0]
        00F0000;
        """;

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Chart formats: " + label);
    }

    public static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("neko-formats-");
        try
        {
            string folder = root.FullName;
            foreach (string name in new[] { "music.ogg", "other.ogg", "fx.wav", "art.png" })
                File.WriteAllText(Path.Combine(folder, name), name);
            foreach (var (name, source) in new[] { ("map.MC", Malody), ("map.qua", Quaver), ("set.sm", Sm), ("set.SSC", Ssc) })
                File.WriteAllText(Path.Combine(folder, name), source, new UTF8Encoding(true));
            var scan = await ChartScanner.ScanAsync(folder);
            Check(scan.Issues.Count == 0, string.Join(", ", scan.Issues.Select(s => s.Reason)));
            Check(scan.Sets.Count == 4 && scan.Charts.Count == 7 && scan.Charts.All(PlayFiles.Supported), "mixed folder");
            var refresh = await ChartScanner.ScanAsync(folder, scan);
            Check(refresh.Progress.Reused == 7 && refresh.Charts.SequenceEqual(scan.Charts), "multi-chart cache");
            foreach (var item in refresh.Charts)
            {
                var m = await item.ReadMetadataAsync();
                using var files = PlayFiles.Open(item, default);
                var chart = files.Chart;
                Check(item.OsuMd5 == null && item.Sha256?.Length == 64 && m == item.Metadata &&
                    item.Background != null && chart.Count == m.NoteCount && chart.EndMs == m.EndTimeMs &&
                    chart.Keys == m.Keys && File.Exists(files.AudioPath), "details / play identity");
                if (m.Format == ChartFormat.Malody)
                {
                    Check(m is { TitleUnicode: "标题", PreviewTimeMs: 2500, HoldCount: 1, Creator: "猫" } &&
                        chart.Lane(0)[0].StartMs == 150 && chart.Lane(3)[0] is { StartMs: 1150, EndMs: 1775 },
                        "Malody beat origin, fraction, tempo change and offset");
                    Check(chart.ScrollProfile.HasSv && chart.Timing.PeriodAt(1400) == 250 && chart.Timing.ScrollPosition(1750) <
                        chart.Timing.ScrollPosition(1650) && chart.Samples.Cues.Single().At == 450, "Malody effects");
                    await Samples(files);
                }
                else if (m.Format == ChartFormat.Quaver)
                    Check(m is { Title: "Test: #7", Artist: "It's a test", PreviewTimeMs: 333 } &&
                        chart.Count == 3 && chart.Lane(6)[0].Sample.Flags == 10 && chart.Lane(0)[0].Kind == NoteKind.Mine &&
                        chart.Samples.Cues.Single().At == 100 && chart.Samples.Layers.Length == 2, "Quaver YAML and sample layers");
                else if (chart.Keys == 4 && m.Title.StartsWith("Time"))
                {
                    Check(m is { DifficultyIndex: 1, Title: "Time: Test; Mix", Creator: "Mapper", PreviewTimeMs: 2500 } &&
                        chart.Lane(0)[0].StartMs == 125 && chart.Lane(1)[0] is { StartMs: 625, EndMs: 2375 } &&
                        chart.Lane(2)[0].StartMs == 1375 && chart.Lane(3)[0].StartMs == 2875, "SM delay before row, stop after row");
                    Check(chart.ScrollProfile.HasSv && chart.Timing.ScrollPosition(1125) == chart.Timing.ScrollPosition(1875) &&
                        chart.Timing.NextBar(125) == 2875, "stop scroll and bar grid");
                }
                else if (m is { Title: "Split", Keys: 7 })
                    Check(m is { DifficultyIndex: 1, Difficulty: "Seven", InitialBpm: 240, Creator: "猫" } &&
                        chart.Count == 4 && chart.Lane(1)[0] is { StartMs: 500, EndMs: 750 } &&
                        chart.Lane(6)[0].StartMs == 1250 && chart.Lane(6)[0].Sample.Layer != 0 &&
                        File.ReadAllText(files.AudioPath) == "other.ogg", "SSC local timing, warp, fake, #NOTES2 and music");
                Replay(chart);
            }
            await Packages(folder);
            await DamagedCharts(folder);
            Osu();
            Specials();
            await SimfileLayoutChecks.Run();
            Console.WriteLine("Four-format import, timing, playback and sample checks passed");
        }
        finally { root.Delete(recursive: true); }
    }

    internal static void Replay(PlayChart chart)
    {
        var inputs = ManiaBeatmapModTransformer.AutoInputs(chart);
        foreach (int step in new[] { 7, 33, 5000 })
        {
            var judge = new Judgement(chart);
            double frame = -1000;
            foreach (var input in inputs)
            {
                while (frame < input.TimeMs) { judge.Advance(frame); frame += step; }
                judge.Apply(input);
            }
            judge.Advance(chart.EndMs + 500);
            Check(judge.Result.Count == chart.Count && judge.Result.Miss == 0 && judge.Score == 1_000_000,
                $"replay at {step} ms, {judge.Result}");
        }
    }

    private static async Task Packages(string folder)
    {
        foreach (var (ext, name, source, count) in new[]
                 { (".mcz", "a.mc", Malody, 1), (".qp", "b.QUA", Quaver, 1),
                   (".smzip", "c.ssc", Ssc, 2), (".zip", "d.sm", Sm, 3) })
        {
            string path = Path.Combine(folder, "pack" + ext);
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                void Put(string entry, string text)
                {
                    using var output = zip.CreateEntry("Pack/子目录/" + entry).Open();
                    output.Write(Encoding.UTF8.GetBytes(text));
                }
                Put(name, source);
                Put("MUSIC.OGG", "music.ogg");
                Put("other.ogg", "other.ogg");
                Put("art.png", "cover");
                Put("FX.wav", "fx");
                if (ext == ".mcz") Put("other.mc", Malody.Replace("\"mode\":0", "\"mode\":3"));
            }
            var scan = await ChartScanner.ScanAsync(path);
            Check(scan.Sets.Count == 1 && scan.Charts.Count == count && scan.Issues.Count == 0, ext + " set");
            foreach (var item in scan.Charts)
            {
                string[] temp;
                using (var opened = PlayFiles.Open(item, default))
                {
                    temp = [opened.AudioPath, .. opened.SamplePaths];
                    Check(temp.All(File.Exists) && File.ReadAllText(opened.AudioPath) == item.Metadata.AudioName &&
                        opened.Chart.Keys == item.Metadata.Keys && item.Background?.Entry?.EndsWith("art.png") == true &&
                        (await item.ReadMetadataAsync()).DifficultyIndex == item.Metadata.DifficultyIndex, ext + " member");
                }
                Check(!temp.Any(File.Exists), ext + " releases temporary files");
            }
        }
    }

    private static async Task DamagedCharts(string folder)
    {
        var bad = Directory.CreateDirectory(Path.Combine(folder, "errors")).FullName;
        File.WriteAllText(Path.Combine(bad, "bad.mc"), Malody.Replace("[1,1,2]", "[1,1,0]"));
        File.WriteAllText(Path.Combine(bad, "bad.qua"), "Mode: Keys4\nHitObjects: [{");
        File.WriteAllText(Path.Combine(bad, "scratch.qua"), Quaver + "\nHasScratchKey: true");
        File.WriteAllText(Path.Combine(bad, "unsafe.mc"), Malody.Replace("music.ogg", "../music.ogg"));
        File.WriteAllText(Path.Combine(bad, "music.ogg"), "audio");
        var file = Path.Combine(bad, "two.sm");
        File.WriteAllText(file, Sm.Replace("0200", "02000").Replace("pump-single", "lights-cabinet"));
        var result = await ChartScanner.ScanAsync(bad);
        Check(result.Issues.Count == 3 && result.Charts.Count(PlayFiles.Supported) == 1 &&
            result.Charts.Single(PlayFiles.Supported).Metadata.DifficultyIndex == 2, "isolate bad rows, modes and paths");
        Check(result.Issues.All(i => Issue.FromMessage(i.Reason) == i.Reason) &&
            result.Issues.Any(i => i.Reason.Contains("issue.quaver.yaml")) &&
            result.Issues.Any(i => i.Reason.Contains("issue.sim.difficulty")), "localized chart scan failures");
        Check(ChartReader.ReadPlayable(File.ReadAllBytes(file), ".sm").Keys == 7,
            "default difficulty skips unsupported and broken blocks");
        File.AppendAllText(file, "\n// changed");
        try { using var opened = PlayFiles.Open(result.Charts.Single(PlayFiles.Supported), default); throw new Exception("stale chart"); }
        catch (InvalidDataException) { }
        File.WriteAllText(file, Sm.Replace("#MUSIC:music.ogg;", ""));
        Check((await ChartScanner.ScanAsync(file)).Charts.All(PlayFiles.Supported), "unique song fallback");
    }

    private static void Osu()
    {
        var chart = ChartReader.ReadMania("""
            osu file format v4
            [General]
            Mode:3
            [Difficulty]
            CircleSize:7
            [Events]
            Sample,100,0,"click,2.wav",50
            [TimingPoints]
            0,-50,4,2,2,70,0,0
            0,500,4,1,0,100,1,0
            500,NaN,4,1,0,100,0,0
            [HitObjects]
            73.2,192,200,1,0,0:0:0:0:
            512,192,500,128,0,800:0:0:0:70:clip.ogg
            """u8);
        Check(chart.Lane(1)[0].StartMs == 224 && chart.Lane(6)[0].EndMs == 824 &&
            chart.Timing.ScrollPosition(524) - chart.Timing.ScrollPosition(24) == 1000 &&
            chart.Samples.Cues.Single().At == 124 && chart.Samples.Files.Contains("soft-hitnormal2.wav") &&
            chart.Samples.Files.Contains("clip.ogg"), "osu!mania legacy offset, simultaneous SV, sample index and hold");
        Replay(chart);

        var legacy = """
            osu file format v10
            [General]
            Mode:3
            [Difficulty]
            HPDrainRate:5
            OverallDifficulty:5
            ApproachRate:0
            CircleSize:4
            SliderMultiplier:2
            [TimingPoints]
            0,500,4,1,0,70,1,0
            500,-50,4,1,0,70,0,0
            [HitObjects]
            256,192,100,12,0,1100,0:0
            448,192,500,6,0,L|248:192,2,200,0|0,0:0|0:0,0:0:0:0:hit.wav
            256,192,1200,8,0,1275,0:0
            """u8;
        var parsed = ChartReader.ReadMania(legacy);
        Check(ChartReader.Read(legacy, ".osu") is { NoteCount: 3, HoldCount: 2, EndTimeMs: 1200 } &&
            parsed.Lane(0)[0].EndMs == 1100 && parsed.Lane(3)[0].EndMs == 1000 &&
            parsed.Lane(3)[0].Sample.Layer != 0 && parsed.Lane(0)[1].StartMs == 1200,
            "legacy mania sliders, inherited speed and seeded spinner columns");
        Replay(parsed);
    }

    private static void Specials()
    {
        var chart = ChartReader.ReadPlayable("""
            #TITLE:Special;#BPMS:0=120;
            #NOTES:dance-single::Hard:12:0:
            4000
            0M00
            00L0
            3000;
            """u8, ".sm");
        Replay(chart);
        var judge = new Judgement(chart);
        judge.Apply(new(0, 0, true));
        judge.Apply(new(500, 1, true));
        judge.Apply(new(900, 2, true));
        judge.Apply(new(1000, 2, false));
        judge.Advance(2000);
        Check(judge.Result is { Perfect: 1, Miss: 2 }, "roll timeout, pressed mine and lift on release");
        var warp = ChartReader.ReadPlayable("""
            #BPMS:0=120;#STOPS:1=-0.5;
            #NOTES:dance-single::Hard:12:0:
            1000
            0100
            0010
            0001;
            """u8, ".sm");
        Check(warp.Count == 3 && warp.Lane(2)[0].StartMs == 500, "negative SM stop converted to warp");
        var thirds = ChartReader.ReadPlayable("""
            #BPMS:0=120;#WARPS:0=0.667;#FAKES:1=0.667;#SPEEDS:2=2=1=0;
            #NOTEDATA:;#STEPSTYPE:dance-single;
            #NOTES:
            1000
            0100
            0010
            1000
            0100
            0001
            0000
            0000
            0000
            0000
            0000
            0000;
            """u8, ".ssc");
        Check(thirds.Count == 2 && thirds.Lane(2)[0].StartMs == 0 && thirds.Lane(3)[0].StartMs == 500 &&
            Math.Abs(thirds.Timing.ScrollScale(2750d / 3) - 1.5) < .0001, "fractional warp/fake endpoints and speed ramp");
        Check(!thirds.ScrollProfile.HasSv, "SPEEDS after the last note cannot move the field");
        var dense = new PlayChart(4, [
            new Note(0, 500, 500) { Kind = NoteKind.Mine }, new Note(0, 525, 525),
            new Note(1, 500, 500) { Kind = NoteKind.Mine }, new Note(1, 540, 540) { Kind = NoteKind.Lift }
        ]);
        Replay(dense);
        var held = new Judgement(dense);
        held.Apply(new(300, 0, true));
        held.Advance(500);
        Check(held.Result.Miss == 1 && held.LastHitMs == 500, "mine under held key");
        var silent = ChartReader.ReadPlayable(Encoding.UTF8.GetBytes(Malody.Replace("\"vol\":80", "\"vol\":0")), ".mc");
        Check(silent.Lane(0)[0].Sample is { Muted: true, Layer: 0 }, "explicitly muted Malody key");
    }

    private static async Task Samples(PlayFiles files)
    {
        var engine = new SampleClock();
        await using var audio = new AudioSession(engine);
        var session = new PlaySession(files.Chart, audio, new(files.AudioPath, 0, "", 48000, 0));
        await session.PrepareSoundsAsync(null, null, default, files.SamplePaths);
        await session.StartAsync(false, default);
        session.Tick(engine.At(150), 1000, 0, true);
        session.Tick(engine.At(450), 1000);
        session.Tick(engine.At(451), 1000);
        Check(engine.Gains.SequenceEqual([.8, .25]), "hit and scheduled sound gain");
        await session.StopAsync();
        await session.StartAsync(true, default);
        session.Tick(1600, 1000);
        Check(engine.Gains.Count == 2, "pause does not replay sound cues");
        await session.StopAsync();
        await session.StartAsync(false, default);
        session.Tick(engine.At(450), 1000);
        Check(engine.Gains.Count == 3, "retry resets cues");
        await session.StopAsync();
        await session.ReleaseSoundsAsync();
        Check(engine.Prepared == 0, "release chart samples");
    }

    internal sealed class SampleClock : Clock, IPreparedAudioSamplePlayback, ISlicedAudioSamplePlayback
    {
        public readonly List<double> Gains = [];
        public int Prepared;
        public AudioSliceRequest[] Slices = [];
        public ValueTask<PreparedAudioSampleHandle?[]> PrepareSlicesAsync(AudioSliceRequest[] requests, CancellationToken token)
        {
            Slices = requests;
            return ValueTask.FromResult(requests.Select(_ => (PreparedAudioSampleHandle?)new PreparedAudioSampleHandle()).ToArray());
        }
        public ValueTask PrepareSamplesAsync(IReadOnlyCollection<string> paths, CancellationToken token)
        {
            Prepared = paths.Count;
            return default;
        }
        public bool TryGetPreparedSampleHandle(string path, out PreparedAudioSampleHandle handle)
        {
            handle = default;
            return File.Exists(path);
        }
        public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain) { Gains.Add(gain); return true; }
        public bool TriggerSample(string path) => throw new NotSupportedException();
        public bool TriggerSample(string path, double gain) => throw new NotSupportedException();
        public uint StartLoopingSample(string path, double gain) => throw new NotSupportedException();
        public uint StartLoopingPreparedSample(PreparedAudioSampleHandle handle, double gain) => throw new NotSupportedException();
        public bool StopLoopingSample(uint id) => throw new NotSupportedException();
    }
}
