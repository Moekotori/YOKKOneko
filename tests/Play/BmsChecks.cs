using System.IO.Compression;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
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
        #00036:01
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
        Check(summary is { Keys: 7, LaneCount: 8, NoteCount: 4, HoldCount: 2, HasScratch: true, EndTimeMs: 3250 } &&
            chart.Keys == 8 && chart.Count == 4 && chart.EndMs == 3250, "summary parity");
        var samples = chart.Samples;
        string FileAt(int layer) => samples.Files[samples.Layers[layer - 1].File];
        Check(chart.Lane(1)[0].EndMs == 1000 && FileAt(chart.Lane(1)[0].Sample.Layer) == "drum.wav" &&
            chart.Lane(7)[0] is { StartMs: 2000, EndMs: 3250 } &&
            chart.Lane(6)[0] is { StartMs: 2750, Kind: NoteKind.Mine }, "LNOBJ, overlay, mine, LN across stop");
        Check(samples.Cues.Select(c => FileAt(c.Layer)).SequenceEqual(["drum.wav", "upper.wav"]) &&
            chart.Lane(0)[0].StartMs == 1000 && FileAt(chart.Lane(0)[0].Sample.Layer) == "piano.wav",
            "base62, stacked BGM, manual scratch is not premixed");
        var automatic = ChartReader.ReadPlayable(bytes, ".bml", 0, autoScratch: true);
        Check(automatic.Keys == 7 && automatic.Count == 3 && automatic.Lane(0)[0].IsHold &&
            automatic.Samples.Cues.Select(c => c.At).SequenceEqual([0d, 0d, 1000d]), "legacy auto scratch");
        FormatChecks.Replay(automatic);
        Check(chart.Timing.PeriodAt(2250) == 250 && chart.Timing.NextBar(2000) == 2750 &&
            chart.Timing.ScrollPosition(2000) == chart.Timing.ScrollPosition(2250), "BPM and STOP ordering");
        var visuals = new StoryboardPlayer(chart.Storyboard!);
        Check(visuals.Frame(0).Length == 1 && visuals.Frame(1000).Length == 2 &&
            visuals.Frame(1000)[0].Image != visuals.Frame(0)[0].Image &&
            visuals.Board.Video is { StartMs: 2000 }, "BGA timeline");
        var movies = ChartReader.ReadPlayable("""
            #BPM 120
            #BMP01 a.mp4
            #BMP02 b.webm
            #BMP03 still.png
            #00004:01020301
            #00007:0200FF00
            #00111:01
            """u8, ".bms").Storyboard!;
        Check(movies.Videos is [{ StartMs: 0, EndMs: 500 }, { Foreground: true, EndMs: 1000 },
            { Path: "b.webm", StartMs: 500, EndMs: 1000 }, { Path: "a.mp4", StartMs: 1500 }] &&
            new StoryboardPlayer(movies).Frame(1100).Length == 1, "video cut, image interlude, restart and layer");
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
        Check(reverse.Keys == 4 && reverse.Timing.ScrollReversed(1500) && reverse.ScrollProfile.HasSv,
            "SC reverse and SV label");
        var tail = ChartReader.ReadPlayable("#BPM 120\n#WAV01 hit.wav\n#WAV02 end.wav\n#00051:0102"u8, ".bms");
        Check(tail.Samples.Cues is [{ At: 1000 }] && tail.Lane(0)[0].IsHold, "separate end sound");
        var root = Directory.CreateTempSubdirectory("neko-bms-");
        try
        {
            Decks(root.FullName);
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
            var history = new SongHistory(root.FullName);
            Check(scan.Charts.Count == 4 && index.Charts.Length == 3 && index.Double == 1 &&
                index.Five == 1 && index.Seven == 1 &&
                index.Query("BMS DP 10k", 0, SongShelf.All, SongOrder.Title, history).Length == 1 &&
                index.Query("BMS scratch", 0, SongShelf.All, SongOrder.Title, history).Length == 1 &&
                index.Query("format=BMS scratch=yes", 7, SongShelf.All, SongOrder.Title, history).Single().Charts.Length == 1 &&
                index.Query("scratch=no", 5, SongShelf.All, SongOrder.Title, history).Single().Charts.Length == 1 &&
                index.Query("BMS 5k", 7, SongShelf.All, SongOrder.Title, history).Length == 0 &&
                index.QueryPacks("scratch=no", 5, PackKind.Archive) is [{ Five: 1, Seven: 0 }] &&
                index.QueryPacks("scratch=yes", 7, PackKind.Archive) is [{ Five: 0, Seven: 1 }],
                "archive, scratch and DP filtering");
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
            var (excerpt, lease, _) = TrackFiles.OpenPreview(preview, (_, _, _, _, _) => throw new Exception("unneeded mix"), default);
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
            session.Tick(engine.At(0), 1000, 1, true);
            session.Tick(engine.At(0), 1000, 0, true);
            session.Tick(engine.At(1), 1000, 0, false);
            Check(engine.Gains.Count == 2, "invisible scratch sample on empty press");
            session.Tick(engine.At(1000), 1000, 1, false);
            session.Tick(engine.At(1000), 1000, 0, true);
            session.Tick(engine.At(1000), 1000);
            Check(engine.Gains.Count == 3, "keyboard and disc, no double triggers with shared BGM samples");
            await session.StopAsync();
            await session.StartAsync(true, default);
            Check(engine.Request!.StartMilliseconds == 1000, "resume origin");
            await session.StopAsync();
            await session.ReleaseSoundsAsync();
        }
        finally { root.Delete(true); }
        Console.WriteLine("PASS: BMS SP/DP, manual and auto scratch, LN/CN/HCN, mine, BGA, ZIP, replay and resume");
    }

    private static void Decks(string folder)
    {
        var dp = ChartReader.ReadPlayable("""
            #PLAYER 3
            #BPM 120
            #LNOBJ ZZ
            #WAV01 disc.wav
            #WAV02 change.wav
            #00016:01ZZ
            #00011:01
            #00029:01
            #00066:0101
            #00046:0002
            #001D6:01
            #001E6:01
            """u8, ".bme");
        Check(dp.Keys == 16 && dp.Count == 6 && dp.Bms.IsScratch(0) && dp.Bms.IsScratch(15) &&
            dp.Lane(0)[0].IsHold && dp.Lane(15)[0].EndMs == 1000 &&
            dp.Lane(15)[1].Kind == NoteKind.Mine && dp.Samples.KeyChanges is [{ Lane: 15, At: 1000 }],
            "DP scratch LNOBJ, paired hold, mines and invisible sound");
        FormatChecks.Replay(dp);
        var mirrored = ManiaBeatmapModTransformer.Apply(dp, new([ManiaModId.Mirror]));
        Check(mirrored.Lane(7).Length == 1 && mirrored.Lane(8).Length == 1 && mirrored.Lane(15)[0].IsHold &&
            new PracticeRange(100, 750, false).Slice(mirrored).Bms == dp.Bms, "per-deck mirror and practice");
        var five = ChartReader.ReadPlayable("#BPM 120\n#00015:01\n#00056:0101"u8, ".bms");
        Check(five.Keys == 6 && five.Lane(0)[0].IsHold && five.Lane(5).Length == 1, "5K + scratch");
        var solo = ChartReader.ReadPlayable("#BPM 120\n#00016:01"u8, ".bme", 0, autoScratch: true);
        Check(solo.Bms.Manual && solo.Count == 1, "scratch-only stays playable");
        var miss = new Judgement(solo);
        miss.Advance(500);
        Check(miss.Result.Miss == 1, "ignored disc is a miss");
        var simultaneous = ChartReader.ReadPlayable("#BPM 120\n#00011:01\n#00016:01"u8, ".bme");
        var rules = new JudgementProfile(JudgeStyle.Bms7, 3);
        var window = new Judgement(simultaneous, profile: rules);
        window.Apply(new(25, 0, true));
        window.Apply(new(25, 1, true));
        Check(window.Result is { Perfect: 1, Great: 1 }, "separate scratch windows");
        var late = new Judgement(simultaneous, profile: rules);
        late.Apply(new(290, 0, true));
        Check(late.Result is { Ok: 1, Miss: 1 }, "scratch timeout inclusive");
        var charge = ChartReader.ReadPlayable("#BPM 120\n#LNMODE 2\n#00056:0101"u8, ".bme");
        var cn = new Judgement(charge, profile: rules);
        cn.Apply(new(0, 0, true));
        cn.Apply(new(1125, 0, false));
        Check(cn.Total == 2 && cn.Result.Perfect == 2, "scratch charge head and independent tail");
        cn = new Judgement(charge, profile: rules);
        cn.Apply(new(0, 0, true));
        cn.Advance(1300);
        Check(cn.Result is { Perfect: 1, Miss: 1 }, "charge requires release");
        HellCharge(rules);
        var mine = ChartReader.ReadPlayable("#WAV00 mine.wav\n#000D6:0K"u8, ".bme");
        var damage = new Judgement(mine);
        damage.Apply(new(0, 0, true));
        Check(mine.Samples is { MineLayer: 1, Cues.Length: 0 } && damage.TriggeredMines == 1 &&
            Math.Abs(damage.Health.Value - .9) < 1e-8, "disc mine damage and separate WAV00");
        var queue = new LaneInputQueue();
        queue.Capture(42, 15, true);
        Check(queue.TryRead(42, out var edge) && edge.Lane == 15 && edge.Down, "raw right scratch");
        var store = new ReplayStore(folder);
        foreach (int keys in new[] { 4, 6, 7, 8, 12, 16 })
        {
            PlayInput[] inputs = [new(0, keys - 1, true), new(2, 0, false) { RegripCode = 1 << keys },
                new(5, keys - 1, false)];
            var profile = new JudgementProfile(JudgeStyle.Bms7, 3) { BmsPercent = 90 };
            var id = store.Save("test", ChartFormat.Bms, keys, 0, profile, ManiaModSet.Empty, inputs);
            var saved = store.Open(id, "test", ChartFormat.Bms, keys == 7 ? 8 : keys, keys == 7 ? 7 : null);
            Check(saved.Replay.Keys == keys && saved.Replay.Inputs.SequenceEqual(inputs) &&
                saved.Replay.Profile == profile, $"replay {keys} with exact judge percent");
        }
    }

    private static void HellCharge(JudgementProfile rules)
    {
        var chart = ChartReader.ReadPlayable("#BPM 120\n#LNMODE 3\n#00056:01\n#00156:01"u8, ".bme");
        var live = new Judgement(chart, profile: rules);
        var replay = new Judgement(chart, profile: rules);
        foreach (var judge in new[] { live, replay })
        {
            judge.Apply(new(0, 0, true));
            judge.Apply(new(450, 0, false));
            double afterDrop = judge.Health.Value;
            Check(afterDrop < 1 && judge.Result is { Perfect: 1, Miss: 1 } && !judge.Holding(0),
                "HCN premature release settles POOR immediately");
            judge.Advance(699);
            Check(judge.Health.Value == afterDrop, "HCN carries signed partial interval");
            judge.Advance(700);
            double dipped = judge.Health.Value;
            Check(dipped < afterDrop && judge.Result.Count == 2, "HCN drain without extra judgements");
            judge.Apply(new(700, 0, true));
            if (judge == live)
                for (int ms = 701; ms < 1700; ms += 17) judge.Advance(ms);
            judge.Advance(1700);
            Check(judge.Health.Value > dipped && judge.Result is { Count: 2, Miss: 1 }, "HCN recovery after regrip");
            judge.Apply(new(2000, 0, false));
        }
        Check(live.Health.Value == replay.Health.Value && live.Result == replay.Result &&
            live.Result.Count == 2, "HCN frame-independent gauge and endpoint count");
    }
}
