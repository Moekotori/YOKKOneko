using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Play;

internal static class BeatScrollChecks
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("Beat scroll: " + detail);
    }

    public static void Run()
    {
        Malody();
        Fractional();
        Warps();
        SimfileVersions();
        Speeds();
        Bms();
        Console.WriteLine("Beat scroll jumps, warps, ramps, pauses, preview and CS passed");
    }

    private static void Malody()
    {
        var chart = ChartReader.ReadPlayable("""
            {"meta":{"mode":0,"mode_ext":{"column":4}},
             "time":[{"beat":[0,0,1],"bpm":120}],
             "effect":[{"beat":[3,0,1],"jump":800},{"beat":[1,0,1],"jump":-400},
                 {"beat":[1,0,1],"jump":-400}],
             "note":[{"beat":[0,0,1],"column":0,"endbeat":[4,0,1]},
                 {"beat":[1,0,1],"column":1},{"beat":[2,0,1],"column":1},
                 {"beat":[0,0,1],"type":1,"sound":"demo.ogg","offset":100}]}
            """u8, ".mc");
        var t = chart.Timing;
        Check(chart.Lane(0)[0] is { StartMs: -100, EndMs: 1900 } && chart.Lane(1)[0].StartMs == 400 &&
            t.ScrollPosition(399) == 399 && t.ScrollPosition(400) == -400 &&
            t.ScrollPosition(1399) == 599 && t.ScrollPosition(1400) == 1400, "signed jumps and audio offset");
        Check(t.ScrollRange(0, 550) == new ScrollBounds(-400, 400) &&
            t.ScrollRange(400, 550) == new ScrollBounds(-400, -250), "both limits, outgoing side on exact seek");
        var preview = new PreviewScroll(chart, false);
        var view = new ScrollView(chart, false);
        foreach (double now in new[] { 0d, 420, 1399, 1450, 0 })
        {
            view.BeginFrame(now, 1, -120, 250);
            preview.BeginFrame(now, 1, -120, 250);
            Check(view.Project(0, 0, true) == preview.Project(0, 0, out _), "held body after seeks");
            if (now == 0)
                Check(preview.VisibleNotes(1, out _).SequenceEqual([1]) &&
                    view.VisibleNotes(1, 0, false).SequenceEqual([1]) && view.Project(1, 1, false).Head == 100,
                    "a later tap returns from outside the window");
        }
        var cs = new ManiaModSet([ManiaModId.ConstantSpeed]);
        var track = ChartProgress.Build(chart, ManiaModSet.Empty, 2000);
        Check(track.JumpCounts.SequenceEqual([1, 1]) && track.FirstJumpMs.SequenceEqual([400d, 1400]) &&
            ChartProgress.Build(chart, cs, 2000) is { JumpCounts.Length: 0, FirstJumpMs.Length: 0 },
            "jump markers and constant speed");
        var locked = new PreviewScroll(chart, true);
        locked.BeginFrame(0, 1, -120, 500);
        Check(chart.ScrollProfile.HasSv && chart.ScrollProfile.SuppressedBy(cs) &&
            locked.Project(1, 0, out _).Head == 400 && ChartProgress.Build(chart, cs, 2000).HighSpeed.Length == 0,
            "jump-only chart, search label and constant-speed practice");
        FormatChecks.Replay(chart);
    }

    private static void Fractional()
    {
        var chart = ChartReader.ReadPlayable("""
            {"meta":{"mode":0},"time":[{"beat":[0,0,1],"bpm":180}],
             "effect":[{"beat":[1,0,1],"jump":1200}],
             "note":[{"beat":[0,0,1],"column":0,"endbeat":[1,0,1]},{"beat":[1,0,1],"column":1}]}
            """u8, ".mc");
        var view = new ScrollView(chart, false);
        view.BeginFrame(200, 1, -20, 1000);
        Check(chart.EndMs == 333 && chart.ScrollProfile.HasSv && view.VisibleNotes(1, 0, false).IsEmpty &&
            Math.Abs(view.Project(1, 0, false).Head - 1333.3333) < .001 &&
            view.Project(1, 0, false).Head == view.Project(0, 0, true).Tail,
            "fractional head and tail stay on the far side of a jump while judgement stays rounded");
        view.BeginFrame(1000d / 3, 1, -20, 1000);
        Check(Math.Abs(view.Project(1, 0, false).Head) < .001, "landing on a fractional jump");
        var preview = new PreviewScroll(chart, false);
        preview.BeginFrame(333.1, 1, -20, 1500);
        Check(preview.VisibleNotes(0, out _).Length == 1 && preview.VisibleNotes(1, out _).Length == 1,
            "the preview keeps both endpoints until the actual jump");
        Check(new PracticeRange(100, 200, false).Slice(chart).Lane(0)[0].ScrollEndMs == 200,
            "a trimmed hold must not inherit the original fractional tail");
        var judge = new Judgement(chart, profile: JudgementProfile.Preset(JudgeStyle.OsuLazer)) { Timings = new(chart) };
        judge.Apply(new(0, 0, true));
        judge.Apply(new(332, 1, true));
        judge.Apply(new(333, 0, false));
        var offsets = new ReplayOffsets(judge.Timings.Offsets!);
        var head = offsets.Between(1, 333, 333)[0];
        var tail = offsets.Between(0, 333, 333)[0];
        var (anchor, hit) = view.ProjectOffset(head);
        var cs = new ScrollView(chart, true);
        cs.BeginFrame(300, 1, -20, 1500);
        Check(head.ErrorMs == -1 && tail.ErrorMs == 0 && tail.Tail && Math.Abs(anchor) < .001 &&
            Math.Abs(hit + 1201) < .001 && view.ProjectOffset(tail) == (anchor, anchor) &&
            cs.ProjectOffset(head) == (33f, 32f), "replay offsets on a fractional head and tail");
        FormatChecks.Replay(chart);
    }

    private static void Warps()
    {
        var chart = ChartReader.ReadPlayable("""
            #VERSION:0.83;#BPMS:0=120,3=240;#WARPS:2=2;#SCROLLS:0=1,2=2,3=-1,4=1;
            #NOTEDATA:;#STEPSTYPE:dance-single;#NOTES:
            2000
            0100
            0010
            0001,
            3010
            0001
            0000
            0000;
            """u8, ".ssc");
        var t = chart.Timing;
        Check(chart.Count == 4 && chart.Lane(2)[0].StartMs == 1000 && chart.Lane(3)[0].StartMs == 1250 &&
            t.ScrollPosition(999) == 999 && t.ScrollPosition(1000) == 1500 && t.ScrollPosition(1250) == 2000,
            "a warp keeps signed display beats, including SCROLLS and BPM inside it");
        Check(t.ScrollRange(0, 1000) == new ScrollBounds(0, 1500) && t.NextBar(0) == 1000,
            "simultaneous warp rows create no phantom hold extrema");
        var view = new ScrollView(chart, false);
        view.BeginFrame(500, 1, -30, 1300);
        Check(view.VisibleBars().Contains(1000f) && view.Project(0, 0, true).Tail == 1000,
            "bars and holds cross the same warp");
        FormatChecks.Replay(chart);
        var legacy = ChartReader.ReadPlayable("""
            #BPMS:0=120,1=-120,2=120;
            #NOTES:dance-single::Hard:12:0:
            1000
            0100
            0010
            0001;
            """u8, ".sm");
        Check(legacy.EndMs == 500 && legacy.Count == 2 && legacy.Timing.ScrollPosition(500) == 1500,
            "negative BPM debt converts to a visual and timing warp");
    }

    private static void SimfileVersions()
    {
        foreach (var (version, end) in new[] { ("#VERSION:0.60;", 1000), ("#VERSION:0.70;", 500), ("", 500) })
        {
            var chart = ChartReader.ReadPlayable(System.Text.Encoding.UTF8.GetBytes(version + """
                #BPMS:0=120;#WARPS:1=3;#SCROLLS:5=1,2=1.5;#SPEEDS:3=-2=0=0;
                #NOTEDATA:;#STEPSTYPE:dance-single;#NOTES:
                1000,
                0100;
                """), ".ssc");
            var t = chart.Timing;
            Check(chart.EndMs == end && t.ScrollPosition(end) == 3000 && t.ScrollPosition(200) == 300 &&
                t.ScrollScale(200) == -2 && chart.ScrollProfile.Sections().First().SpeedAt(200) == -3,
                version + " absolute vs relative warp and initial SCROLLS/SPEEDS");
        }
    }

    private static void Speeds()
    {
        var chart = ChartReader.ReadPlayable("""
            #BPMS:0=120;#DELAYS:1=0.25,3=0.5;#STOPS:0=0.25;
            #SPEEDS:3=-1=1=1,1=3=4=0,1=2=4=0;
            #NOTEDATA:;#STEPSTYPE:dance-single;#NOTES:
            1000
            0100
            0010
            0001,
            1000;
            """u8, ".ssc");
        var t = chart.Timing;
        Check(t.ScrollPosition(-250) == -250 && t.ScrollPosition(150) == 0 &&
            chart.Lane(1)[0].StartMs == 1000 && chart.Lane(3)[0].StartMs == 2500,
            "first-row stop does not freeze lead-in or move delay hits");
        Check(Math.Abs(t.ScrollScale(875) - (1 + 125d / 2750)) < 1e-8 &&
            t.ScrollScale(2000) == 2 && t.ScrollScale(2500) == .5 && t.ScrollScale(3000) == -1,
            "row arrival, interrupted beat ramp, second ramp, out-of-order and duplicate controls");
        FormatChecks.Replay(chart);
        var thirds = ChartReader.ReadPlayable("""
            #BPMS:0=120;#DELAYS:0.667=1;#SPEEDS:0=2=0.667=0;
            #NOTEDATA:;#STEPSTYPE:dance-single;#NOTES:
            1000,
            0100;
            """u8, ".ssc");
        Check(thirds.Timing.ScrollScale(400) == 2 && Math.Abs(thirds.Timing.ScrollScale(200) - 1.6) < 1e-8,
            "decimal beat ramp ends on the delay's incoming row");
    }

    private static void Bms()
    {
        foreach (string extension in new[] { ".bms", ".bme", ".bml", ".pms" })
        {
            var chart = ChartReader.ReadPlayable("""
                #BPM 120
                #BASEBPM 240
                #SCROLL01 -2
                #SPEED01 0
                #SPEED02 -3
                #STOP01 48
                #00011:01000001
                #00009:00010000
                #000SC:00010000
                #EXT #000SP:00010000
                #000sp:00000200
                """u8, extension);
            var t = chart.Timing;
            Check(chart.EndMs == 2000 && t.ScrollPosition(500) == 250 && t.ScrollPosition(1000) == 250 &&
                t.ScrollPosition(1500) == -250 && t.ScrollScale(499) == 1 && t.ScrollScale(500) == 0 &&
                t.ScrollScale(1500) == -3 && chart.ScrollProfile.HasSv, extension + " SP, SC, STOP and BASEBPM");
            var view = new ScrollView(chart, false);
            view.BeginFrame(1500, 1, -250, 1800);
            Check(view.Project(0, 1, false).Head == 1500, extension + " simultaneous negative scale and velocity");
            FormatChecks.Replay(chart);
        }
    }
}
