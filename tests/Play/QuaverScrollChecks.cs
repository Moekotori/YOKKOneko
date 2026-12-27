using System.IO.Compression;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

static class QuaverScrollChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Quaver: " + label);
    }

    private static PlayChart Read(string text) => ChartReader.ReadPlayable(Encoding.UTF8.GetBytes(text), ".qua");

    private const string Grouped = """
        Mode: Keys7
        Title: 'Fold: 7K'
        AudioFile: music.ogg
        BPMDoesNotAffectScrollVelocity: true
        InitialScrollVelocity: 1
        TimingPoints:
        - {Bpm: 120, Signature: Triple}
        - {StartTime: 500, Bpm: 60, Hidden: true}
        - {StartTime: 1000, Bpm: 240}
        SliderVelocities:
        - {StartTime: 650, Multiplier: 1}
        - {StartTime: 300, Multiplier: -1}
        - {StartTime: 450}
        - {StartTime: 500, Multiplier: -1}
        - {StartTime: 800, Multiplier: 5}
        ScrollSpeedFactors:
        - {StartTime: 800, Multiplier: 1}
        - {StartTime: 900, Multiplier: 3}
        - {StartTime: 900, Multiplier: -1}
        TimingGroups:
          Reverse: !ScrollGroup
            InitialScrollVelocity: -1
            ScrollVelocities:
            - {StartTime: 100, Multiplier: -2}
            ScrollSpeedFactors:
            - {Multiplier: 1}
            - {StartTime: 200, Multiplier: 2}
          "$Global": !ScrollGroup
            InitialScrollVelocity: -0.5
            ScrollVelocities:
            - {StartTime: 800, Multiplier: 2}
            ScrollSpeedFactors:
            - {StartTime: 1100, Multiplier: 1}
        HitObjects:
        - {Lane: 1, StartTime: 200}
        - {Lane: 1, StartTime: 650}
        - {Lane: 1, StartTime: 900, TimingGroup: Missing}
        - {Lane: 2, StartTime: 150, EndTime: 800}
        - {Lane: 3, StartTime: 100, EndTime: 475}
        - {Lane: 4, StartTime: 50, TimingGroup: Reverse}
        - {Lane: 4, StartTime: 250}
        - {Lane: 5, StartTime: 300, TimingGroup: "$Global"}
        - {Lane: 7, StartTime: 1250, TimingGroup: Reverse}
        """;

    public static async Task Run()
    {
        Legacy();
        Stacked();
        ExtremeChanges();
        await SharedGroups();
        var chart = Read(Grouped);
        var t = chart.Timing;
        int reverse = chart.Lane(3)[0].ScrollGroup, global = chart.Lane(4)[0].ScrollGroup;
        Check(chart.Keys == 7 && chart.Count == 9 && chart.Lane(0)[2].ScrollGroup == 0, "mode and fallback");
        Check(t.ScrollPosition(475) == 150 && t.ScrollPosition(650) == 0 && t.ScrollReversed(490),
            "stop, reverse and remembered direction");
        Check(t.ScrollPosition(250, reverse) == -400 && t.ScrollPosition(250, global) == -125,
            "per-note groups and global initial");
        Check(t.ScrollPosition(900) == 350 && t.ScrollPosition(900, reverse) == -1300,
            "global override including simultaneous local signal");
        Check(t.ScrollScale(100, reverse) == 1.5 && t.ScrollScale(799) == 1 && t.ScrollScale(850) == 2 &&
            t.ScrollScale(900) == -1 && t.ScrollScale(1000) == 0 && t.ScrollScale(1150) == 1,
            "SSF interpolation, discontinuity and zero crossing");
        Check(t.ScrollRange(150, 800) == new ScrollBounds(0, 300) && t.NextBar(0) == 1000,
            "interior extrema and hidden timing lines");
        var view = new ScrollView(chart, false);
        view.BeginFrame(0, 1, -80, 90);
        Check(view.VisibleNotes(0, 0, false).SequenceEqual([1]) && view.VisibleNotes(0, 2, false).IsEmpty,
            "visible note beyond an offscreen note, cursor exclusion");
        Check(view.VisibleNotes(1, 0, false).SequenceEqual([0]) && view.VisibleNotes(3, 0, false).SequenceEqual([0]),
            "fold passing through window with both ends outside, negative side");
        Check(view.Project(chart.Lane(2)[0], false).FlipTail, "tail inside a stop following reverse");
        var hold = chart.Lane(1)[0];
        var span = SkinGeometry.Hold(view.Project(hold, false), 100, .2f);
        Check(span.Min == 0 && span.Max == 300, "tail cut keeps interior extent");
        view.BeginFrame(550, 1, -80, 90);
        var held = view.Project(hold, true);
        Check(held.Head == 0 && held.Min == -100 && held.Max == 50, "held span excludes past turns");
        view.BeginFrame(900, 1, -300, 300);
        Check(view.Project(chart.Lane(0)[2], false).Head == 0 && view.VisibleBars().Contains(-200f),
            "negative zoom applies to bars and notes around the same receptor");
        view.BeginFrame(1000, 1, -80, 90);
        Check(view.Project(hold, false).Max == 0 && view.VisibleBars().Length == 1, "zero zoom");
        view.BeginFrame(0, 1, -80, 90);
        Check(view.VisibleNotes(0, 0, false).SequenceEqual([1]), "seeking backwards is stateless");
        var legacy = Read("LegacyLNRendering: true\n" + Grouped);
        Check(legacy.Timing.ScrollRange(150, 800) == new ScrollBounds(150, 150), "legacy hold endpoints");
        var constant = new ScrollView(chart, true);
        constant.BeginFrame(100, .5, -100, 200);
        Check(constant.Project(chart.Lane(3)[0], false).Head == -25 &&
            constant.Project(hold, false).Max == 350, "constant speed ignores every group and SSF");
        await Replay(chart);
        await Package();
        Console.WriteLine("Quaver SV checks passed");
    }

    private static async Task SharedGroups()
    {
        const string text = """
            Mode: Keys4
            BPMDoesNotAffectScrollVelocity: true
            InitialScrollVelocity: &unit 1
            TimingPoints: [{Bpm: 120}]
            TimingGroups:
              &name Back: &back !ScrollGroup
                InitialScrollVelocity: -1
                ScrollVelocities: &moves
                  - StartTime: &stop 100
                    Multiplier: .NaN
                  - StartTime: 200
                    Multiplier: *unit
                ScrollSpeedFactors: &zoom
                  - StartTime: *stop
                    Multiplier: *unit
                  - StartTime: 300
                    Multiplier: -1
              Other: *back
            SliderVelocities: *moves
            ScrollSpeedFactors: *zoom
            HitObjects:
            - {Lane: 1, StartTime: 50, EndTime: 600, TimingGroup: *name}
            - {Lane: 1, StartTime: 300, TimingGroup: Other}
            - {Lane: 2, StartTime: 400}
            """;
        var chart = Read(text);
        var t = chart.Timing;
        int back = chart.Lane(0)[0].ScrollGroup, other = chart.Lane(0)[1].ScrollGroup;
        Check(ChartReader.Read(Encoding.UTF8.GetBytes(text), ".qua")?.NoteCount == 3 &&
            chart.HasStacks && chart.ScrollProfile.HasSv && back != 0 && other != back,
            "shared groups, aliased group names and stacked notes");
        Check(t.ScrollPosition(150, back) == -100 && t.ScrollPosition(250, other) == -50 &&
            t.ScrollPosition(250) == 150 && t.ScrollScale(150, other) == .5 && t.ScrollScale(200) == 0,
            "scalar, list and group aliases preserve separate initial velocities");
        var preview = new PreviewScroll(chart, false);
        preview.BeginFrame(350, 1, -500, 500);
        Check(preview.VisibleNotes(0, out var elapsed).SequenceEqual([0]) && elapsed == -250 &&
            preview.Project(0, 0, out var hold) is { Head: 0, Tail: -250 } && hold,
            "held tail remains after a nested tap and negative SSF");
        preview.BeginFrame(150, 1, -500, 500);
        Check(preview.VisibleNotes(0, out _).SequenceEqual([1, 0]) &&
            preview.Project(0, 1, out _).Head == 50, "seek backwards through stopped stack");
        foreach (string invalid in new[] { text.Replace("*back", "*moves"), text.Replace("*moves", "*unknown"),
                     text.Replace("*stop", "*back") })
        {
            try { Read(invalid); }
            catch (InvalidDataException) { continue; }
            throw new Exception("Quaver: invalid typed alias accepted");
        }
        await Replay(chart);
    }

    private static void ExtremeChanges()
    {
        const string markers = """
            Mode: Keys4
            TimingPoints:
            - {StartTime: 200, Bpm: 120}
            - {StartTime: .nan, Bpm: 120}
            - {StartTime: .nan, Bpm: 120}
            - {Bpm: 120}
            - {StartTime: 200, Bpm: 120}
            - {StartTime: 900, Bpm: 240}
            - {StartTime: 950, Bpm: 120}
            HitObjects: [{Lane: 1, StartTime: 1000}]
            """;
        var timing = Read(markers).Timing;
        Check(ChartReader.Read(Encoding.UTF8.GetBytes(markers), ".qua")?.CommonBpm == 240 &&
            timing.NextBar(-1) == 0 && timing.PeriodAt(100) == 500, "NaN timing markers affect only published BPM");

        const string jump = """
            Mode: Keys4
            BPMDoesNotAffectScrollVelocity: true
            InitialScrollVelocity: 1
            TimingPoints: [{Bpm: 120}]
            SliderVelocities:
            - &warp {StartTime: 250060, Multiplier: 1.28e18}
            - {StartTime: 250060, Multiplier: 0}
            - *warp
            - {StartTime: 250060.015625, Multiplier: 0.25}
            ScrollSpeedFactors:
            - &zoom {StartTime: 137640.984375, Multiplier: 1}
            - *zoom
            - {StartTime: 137641, Multiplier: 0.5}
            - {StartTime: 200000, Multiplier: 1}
            HitObjects:
            - {Lane: 1, StartTime: 250060, EndTime: 252935}
            - {Lane: 2, StartTime: 251001}
            """;
        var chart = Read(jump);
        Check(chart.Timing.ScrollPosition(251000) > 1e16 && chart.Timing.ScrollScale(137640.9921875) == .5,
            "aliased velocity and one-float SSF transition");
        var view = new ScrollView(chart, false);
        view.BeginFrame(251000, 1, -100, 600);
        var held = view.Project(chart.Lane(0)[0], true);
        Check(held.Head == 0 && held.Tail == 483.75f && held.Max == held.Tail &&
            view.Project(chart.Lane(1)[0], false).Head == .25f && view.VisibleNotes(1, 0, false).SequenceEqual([0]),
            "subpixel distances after a jump larger than the exact integer range of a double");
        var zoom = ScrollTrack.FromKeyframes(1, [], [new(0, 3e38f), new(100, -3e38f)]);
        var extreme = new PlayChart(4, [new(0, 100, 200)], new ChartTiming([], [zoom]));
        var projected = new ScrollView(extreme, false);
        projected.BeginFrame(0, 2, -20, 80);
        var large = projected.Project(extreme.Lane(0)[0], false);
        Check(float.IsFinite(large.Head + large.Tail) && large.Head > 80 &&
            extreme.Timing.ScrollScale(50) == 0 && extreme.Timing.ScrollScale(75) < 0,
            "opposite finite SSF endpoints cannot overflow interpolation or projection");
        foreach (var invalid in new[] { jump.Replace("*warp", "*missing"), jump.Replace("1.28e18", "1e30") })
        {
            try { Read(invalid); }
            catch (InvalidDataException) { continue; }
            throw new Exception("Quaver: invalid alias or overflowing marker accepted");
        }
    }

    private static void Stacked()
    {
        var timing = new ChartTiming([], [
            ScrollTrack.FromKeyframes(-1, [new(650, 1), new(1800, 0)], [new(0, 0), new(100, 0), new(100, 1)])
        ]);
        var notes = Enumerable.Range(0, 1024).Select(i => new Note(0, i * 10, i * 10));
        var view = new ScrollView(new PlayChart(4, notes, timing), false);
        view.BeginFrame(50, 1, -10, 100);
        Check(view.VisibleNotes(0, 117, false).SequenceEqual([117]), "zero SSF keeps the next unjudged note");
        view.BeginFrame(100, 1, -10, 100);
        Check(view.VisibleNotes(0, 117, false).SequenceEqual([130, 129, 128, 127, 126, 125, 124, 123, 122, 121, 120, 119]),
            "stack separates again at a coincident SSF jump");
        view.BeginFrame(3500, 1, -10, 100);
        var stopped = view.VisibleNotes(0, 350, false);
        Check(stopped.Length is > 0 and < 64 && stopped[^1] == 350, "a long stop keeps bounded visible stacks");
    }

    private static void Legacy()
    {
        var legacy = Read("""
            Mode: Keys4
            TimingPoints:
            - {Bpm: 120}
            - {StartTime: 1000, Bpm: 180}
            - {StartTime: 1000, Bpm: 240}
            - {StartTime: 2500, Bpm: 999}
            SliderVelocities:
            - {StartTime: 250, Multiplier: -2}
            - {StartTime: 1000, Multiplier: 3}
            HitObjects: [{Lane: 4, StartTime: 20, EndTime: 2000}]
            """);
        var t = legacy.Timing;
        Check(t.ScrollPosition(-500) == -250 && t.ScrollPosition(250) == 125 &&
            t.ScrollPosition(1000) == -625 && t.ScrollPosition(1100) == -325,
            "last-release BPM tie, simultaneous override and post-chart points");
        var special = Read("""
            Mode: Keys4
            TimingPoints:
            - {StartTime: 200, Bpm: 120}
            - {StartTime: 300, Bpm: .inf}
            - {StartTime: 301, Bpm: -.inf}
            - {StartTime: 302, Bpm: 0}
            - {StartTime: 500, Bpm: 120}
            SliderVelocities: [{}, {StartTime: 50.25, Multiplier: 0.125}]
            HitObjects: [{StartTime: 2000, Lane: 1}]
            """).Timing;
        Check(special.ScrollPosition(40) == 0 && special.ScrollPosition(51.25) == .12 &&
            special.ScrollPosition(300) - special.ScrollPosition(200) == 100 &&
            special.ScrollPosition(500) - special.ScrollPosition(300) == 256, "fractional SV, reset and special BPMs");
        var groups = Read("""
            Mode: Keys4
            BPMDoesNotAffectScrollVelocity: true
            InitialScrollVelocity: 1
            TimingPoints: [{Bpm: 120}]
            SliderVelocities: [{StartTime: 100, Multiplier: .NaN}]
            TimingGroups: {Unused: {InitialScrollVelocity: 50}}
            HitObjects:
            - {StartTime: 200, Lane: 1, TimingGroup: $Default}
            - {StartTime: 200, Lane: 2, TimingGroup: $Global}
            """);
        Check(groups.Timing.ScrollGroupCount == 2 && groups.Timing.ScrollPosition(200) == 100 &&
            groups.Timing.ScrollPosition(200, groups.Lane(1)[0].ScrollGroup) == 0, "implicit global and NaN SV");
        const string shared = """
            Mode: Keys4
            BPMDoesNotAffectScrollVelocity: true
            InitialScrollVelocity: 1
            TimingPoints: [{Bpm: 120}]
            TimingGroups:
              Named: !ScrollGroup
                ScrollVelocities: [&back {StartTime: 100, Multiplier: -1}]
            SliderVelocities: [*back]
            HitObjects: [{Lane: 1, StartTime: 250}, {Lane: 2, StartTime: 250, TimingGroup: Named}]
            """;
        var reused = Read(shared);
        Check(ChartReader.Read(Encoding.UTF8.GetBytes(shared), ".qua") is { NoteCount: 2 } &&
            reused.Timing.ScrollPosition(250) == -50 && reused.Timing.ScrollPosition(250, 1) == -150,
            "a named group can supply an anchor to the root on scan and play");
        var triple = Read("""
            Mode: Keys4
            TimingPoints: [{StartTime: 0.25, Bpm: 157.25, Signature: Triple}]
            HitObjects: [{StartTime: 180000, Lane: 4}]
            """).Timing;
        float bar = .25f;
        for (int i = 0; i < 128; i++) bar += 3 * (60000f / 157.25f);
        Check(triple.HasExplicitBars && triple.NextBar(bar - 1) == bar, "single-precision timing line progression");
    }

    private static async Task Replay(PlayChart chart)
    {
        await using var audio = new AudioSession(new Clock());
        foreach (var mods in new ManiaModSet[] { new([ManiaModId.Autoplay, ManiaModId.Mirror]),
                     new([ManiaModId.Autoplay, ManiaModId.ConstantSpeed, ManiaModId.DoubleTime]) })
        {
            var play = new PlaySession(chart, audio, new("test", 0, "", 48000, 0), mods);
            foreach (int step in new[] { 7, 33, 4000 })
            {
                await play.StartAsync(false, default);
                for (int stamp = 0; stamp <= 4000; stamp += step) play.Tick(stamp, 1000);
                Check(play.Judge.Result.Perfect == chart.Count, "rate, mirror, retry and frame-independent replay");
                await play.StopAsync();
            }
        }
    }

    private static async Task Package()
    {
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.qp");
        try
        {
            using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
            {
                using (var entry = zip.CreateEntry("folder/keys.QUA").Open()) entry.Write(Encoding.UTF8.GetBytes(Grouped));
                using var audio = zip.CreateEntry("folder/music.ogg").Open();
                audio.Write("OggS"u8);
            }
            var pack = (await ChartScanner.ScanAsync(file)).Charts.Single();
            Check(pack.Metadata.Format == ChartFormat.Quaver && pack.OsuMd5 == null &&
                (await pack.ReadMetadataAsync()).Title == "Fold: 7K", "package summary and identity");
            string path;
            using (var opened = PlayFiles.Open(pack, default))
            {
                path = opened.AudioPath;
                Check(opened.Chart.Timing.ScrollPosition(650) == 0 && File.Exists(path), "package play data");
            }
            Check(!File.Exists(path), "package audio cleanup");
        }
        finally { File.Delete(file); }
    }
}
