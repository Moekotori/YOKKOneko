using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

static class OsuScrollChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("osu!mania: " + label);
    }

    public static async Task Run()
    {
        Timing();
        Bars();
        await HoldMotion(JudgeStyle.OsuStable);
        await HoldMotion(JudgeStyle.OsuLazer);
        foreach (int delay in new[] { -30, 0, 30 })
            await HoldFeedback(delay);
        var chart = ChartReader.ReadMania("""
            osu file format v14
            [General]
            Mode:3
            [Difficulty]
            CircleSize:4
            [TimingPoints]
            0,500,4,1,0,100,1,0
            [HitObjects]
            64,192,100,1,0,0:0:0:30:a.wav
            64,192,100,128,0,900:0:0:0:30:a.wav
            64,192,100,128,0,400:0:0:0:40:b.wav
            64,192,250,1,0,0:0:0:60:a.wav
            64,192,300,128,0,1200:0:0:0:80:b.wav
            64,192,1200,128,0,50:0:0:0:90:a.wav
            """u8);
        Stacks(chart);
        await Sounds(chart);
        Console.WriteLine("osu!mania scroll and stack checks passed");
    }

    private static async Task HoldMotion(JudgeStyle style)
    {
        var chart = new PlayChart(4, [new(0, 1000, 1800), new(0, 2000, 2100), new(1, 1000, 1800)]);
        var replay = new PlayReplay(ChartFormat.OsuMania, "hold", "", 4, JudgementProfile.Preset(style),
            ManiaModSet.Empty, [new(980, 0, true), new(1200, 0, false), new(1300, 0, true),
                new(1350, 0, false), new(1400, 0, true), new(1800, 0, false),
                new(1980, 0, true), new(2100, 0, false)], local: true);
        await using var audio = new AudioSession(new Clock());
        var play = new PlaySession(chart, audio, new("hold", 0, "", 48000, 0), replay: replay);
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        using var driver = new RoundDriver(play, null, []);
        var frame = driver.Frame;
        void Draw(int at)
        {
            driver.Update((long)Math.Round((at - start) * Stopwatch.Frequency / 1000));
            frame.Scroll.BeginFrame(at, 1, -500, 1500);
        }
        Draw(985);
        Check(frame.ProjectNote(0, 0, out bool held, out _) is { Head: 15, Tail: 815 } && held,
            "early grip lights the key without stretching the LN");
        Draw(1090);
        Check(frame.ProjectNote(0, 0, out _, out _) is { Head: 0, Tail: 710 }, "pin at the line");
        if (style == JudgeStyle.OsuStable)
            Check(frame.Result.Combo == 1 && frame.Result.Count == 0, "combo tick without a head judgement");
        Draw(1260);
        Check(frame.ProjectNote(0, 0, out held, out var broken) is { Head: -60, Tail: 540 } &&
            !held && broken == 1200, "release scrolls only the unconsumed body");
        if (style == JudgeStyle.OsuLazer)
            Check(frame.ProjectNote(1, 0, out _, out broken).Head == -260 && broken.HasValue,
                "missed head never attaches to the line");
        Draw(1450);
        Check(frame.ProjectNote(0, 0, out held, out broken) is { Head: -250, Tail: 350 } &&
            held && broken == 1200, "re-grip preserves the first break across skipped frames");
        Check(frame.ProjectNote(0, 1, out held, out broken).Head == 550 && !held && !broken.HasValue,
            "break does not affect the next LN");
        Draw(1990);
        Check(frame.ProjectNote(0, 1, out held, out broken) is { Head: 10, Tail: 110 } && held && !broken.HasValue,
            "short LN keeps its original length on early grip");
        Draw(2099);
        Check(frame.ProjectNote(0, 1, out _, out _) is { Head: 0, Tail: 1 }, "last millisecond of a hold");
        await play.StopAsync();
    }

    private static async Task HoldFeedback(int delay)
    {
        var chart = new PlayChart(4, [new(0, 1000, 1500), new(0, 1600, 2100), new(1, 1000, 1800)]);
        var profile = JudgementProfile.Preset(JudgeStyle.OsuStable);
        PlayInput[] edges = [new(965, 0, true), new(980, 0, false), new(995, 0, true),
            new(1000, 1, true), new(1200, 1, false), new(1550, 0, false),
            new(1600, 0, true), new(1800, 1, true), new(1801, 1, false), new(2100, 0, false)];
        var replay = new PlayReplay(ChartFormat.OsuMania, "ln", "", 4, profile, ManiaModSet.Empty, edges, local: true);
        await using var audio = new AudioSession(new Clock());
        var play = new PlaySession(chart, audio, new("hold", 0, "", 48000, 0), replay: replay,
            plan: new(VisualMs: delay));
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        using var driver = new RoundDriver(play, null, []);
        var frame = driver.Frame;
        var reference = new Judgement(chart, profile: profile);
        int cursor = 0;
        void Draw(int at)
        {
            while (cursor < edges.Length && edges[cursor].TimeMs <= at) reference.Apply(edges[cursor++]);
            reference.Advance(at);
            driver.Update((long)Math.Round((at - start) * Stopwatch.Frequency / 1000));
            frame.Scroll.BeginFrame(frame.DisplayTimeMs, 1, -500, 1500);
            Check(frame.Score == reference.Score && frame.Result == reference.Result, "visuals preserve scoring");
        }
        Draw(1040);
        Check(frame.ProjectNote(0, 0, out var held, out var broken).Head == 0 && held && broken == null &&
            play.Judge.HoldBreakMs(0) == 980, "pre-head recovery only affects presentation");
        Check(frame.Lane(1).HoldGlow.Opacity == .5f, "80ms light attack");
        Draw(1200);
        Check(frame.ProjectNote(1, 0, out _, out _).Head == 0 && frame.Lane(1).HoldGlow.Opacity == 1,
            "detach without a visual-offset jump");
        Draw(1260);
        Check(frame.ProjectNote(1, 0, out _, out _).Head == -60 && frame.Lane(1).HoldGlow.Opacity == .5f,
            "120ms light decay and offset-independent travel");
        Draw(1540);
        Check(frame.VisibleNotes(0).Contains(0) && frame.ProjectNote(0, 0, out _, out _) == default,
            "late grip keeps only the head on the line");
        Draw(1560);
        Check(!frame.VisibleNotes(0).Contains(0) && frame.Lane(0).HoldGlow.Opacity is > 0 and < 1,
            "release removes head and leaves afterglow");
        Draw(1600);
        Check(frame.Lane(0).HoldGlow.Opacity is > 0 and < 1, "next grip ramps from remaining light");
        Draw(2150);
        await play.StopAsync();
    }

    private static void Timing()
    {
        var file = """
            osu file format v14
            [General]
            Mode:3
            [Difficulty]
            CircleSize:7
            [TimingPoints]
            0,-50,4,1,0,60,0,0
            0,500,4,1,0,75,1,0
            0,250,4,1,0,75,1,0
            0,-25,4,2,3,70,0,0
            1000,0.06,4,1,0,100,1,0
            1000,-10,4,1,0,100,0,0
            1001,1E+53,4,1,0,100,1,0
            1003,500,4,1,0,100,1,0
            1200,-100000,4,1,0,100,0,0
            1400,NaN,4,1,0,100,0,0
            2200,500,4,1,0,100,1,0
            1800,100,4,1,0,100,1,0
            2200,250,4,1,0,100,1,0
            2500,500,4,1,0,100,1,0
            [HitObjects]
            36,192,6000,1,0
            """u8;
        var chart = ChartReader.ReadMania(file);
        var t = chart.Timing;
        double Distance(double a, double b) => t.ScrollPosition(b) - t.ScrollPosition(a);
        Check(ChartReader.Read(file, ".osu") is { CommonBpm: 120 } &&
            t.SamplePointAt(0) is { SampleSet: 2, SampleIndex: 3, Volume: 70 } &&
            t.PeriodAt(0) == 500 && Distance(-500, 0) == 2000, "same-time beat, effect and lead-in");
        Check(t.PeriodAt(1001) == 6 && Math.Abs(Distance(1000, 1003) - 2500) < 1e-8 &&
            Distance(1200, 1400) == 2 && Distance(1400, 1600) == 200, "BPM times inherited SV and invalid sentinels");
        Check(t.PeriodAt(2200) == 250 && Distance(2200, 2500) == 600, "out-of-order red blocks");
        Check(chart.ScrollProfile.HasSv, "extreme and inherited SV label");
        var compensated = ChartReader.ReadMania("""
            osu file format v14
            [General]
            Mode:3
            [TimingPoints]
            0,500,4,1,0,100,1,0
            2000,250,4,1,0,100,1,0
            2000,-200,4,1,0,100,0,0
            [HitObjects]
            64,192,3000,1,0
            """u8);
        Check(!compensated.ScrollProfile.HasSv, "green line exactly compensates the BPM change");
        var view = new ScrollView(chart, true);
        Check(view.Position(1003) - view.Position(1000) == 3, "constant speed bypass");
        var separated = """
            osu file format v14
            [General]
            Mode:3
            [TimingPoints]
            0,500,4,1,0,100,1,0
            100,-50,4,1,0,100,0,0
            0,250,4,1,0,100,1,0
            [HitObjects]
            64,192,1000,1,0
            """u8;
        Check(ChartReader.Read(separated, ".osu") is { CommonBpm: 240 } &&
            ChartReader.ReadMania(separated).Timing.PeriodAt(0) == 250, "inherited rows separate red blocks on scan");
    }

    private static void Bars()
    {
        var t = ChartReader.ReadMania("""
            osu file format v14
            [General]
            Mode:3
            [TimingPoints]
            0,500,4,1,0,100,1,0
            2000,250,4,1,0,100,1,8
            3200,250,99999,1,0,100,1,8
            [HitObjects]
            64,192,30000,1,0
            """u8).Timing;
        Check(t.NextBar(0) == 2000 && t.NextBar(2000) == 3000 && t.NextBar(3000) > 30000,
            "inclusive previous bar and omitted first bar with wide meter");
        var chart = new PlayChart(4, [new(0, 2000, 2000)], new ChartTiming([], null,
            Enumerable.Range(0, 500).Select(i => 4d * i).ToArray()));
        foreach (bool constant in new[] { false, true })
        {
            var view = new ScrollView(chart, constant);
            view.BeginFrame(100, 1, -20, 1000);
            var bars = view.VisibleBars();
            Check(bars.Length == 256 && bars[0] == -20 && bars[^1] == 1000, "all visible bars, including past rows");
        }
    }

    private static void Stacks(PlayChart chart)
    {
        var notes = chart.Lane(0);
        Check(chart.Count == 6 && chart.MaxStackSize == 5 && !notes[^1].IsHold &&
            notes[1].EndMs == 900 && notes[2].EndMs == 400, "keep file order, including negative lengths");
        var view = new ScrollView(chart, false);
        view.BeginFrame(0, 1, -50, 1500);
        Check(view.VisibleNotes(0, 0, false).Length == 6, "preserve every stacked object");
        var judge = new Judgement(chart);
        judge.Apply(new(100, 0, true));
        Check(judge.Result.Perfect == 1 && judge.StackHits(0).Length == 3, "shared press");
        judge.Advance(450);
        view.BeginFrame(450, 1, -50, 1500);
        Check(judge.StackHits(0).Length == 2 && judge.Result.Perfect == 3 && judge.HeldEndIndex(0) == 5 &&
            view.VisibleNotes(0, 1, judge.HeldEndIndex(0)).SequenceEqual([1, 4, 5]),
            "hide completed inner notes and keep both active tails");
        judge.Advance(900);
        Check(judge.Holding(0) && judge.Remaining(0)[0].EndMs == 1200 && judge.StackHits(0).IsEmpty,
            "remain held until longest tail");
        judge.Apply(new(1200, 0, false));
        judge.Apply(new(1200, 0, true));
        Check(judge.Result.Perfect == chart.Count, "tail-touching head requires a fresh press");

        foreach (bool pause in new[] { false, true })
        {
            judge = new(chart);
            judge.Apply(new(100, 0, true));
            judge.Advance(150);
            if (pause) judge.Resume(0);
            else judge.Apply(new(150, 0, false));
            Check(judge.Result is { Perfect: 1, Miss: 2 } && judge.Remaining(0)[0].StartMs == 250,
                "early release settles only covered notes");
            judge.Apply(new(250, 0, true));
            judge.Apply(new(270, 0, false));
            judge.Apply(new(300, 0, true));
            judge.Advance(1200);
            Check(judge.Result is { Perfect: 3, Miss: 2 }, "unreached heads still playable");
        }
        var mirrored = ManiaBeatmapModTransformer.Apply(chart, new([ManiaModId.Mirror]));
        var inputs = ManiaBeatmapModTransformer.AutoInputs(mirrored);
        Check(inputs.Length == 4 && inputs[1] == new PlayInput(1200, 3, false), "one action per connected hold");
        var later = new Note(3, 200, 200);
        var first = new Note(3, 100, 100) { Sample = new() { Layer = 1 } };
        var second = first with { Sample = new() { Layer = 2 } };
        List<Note> unsorted = [later, first, new(1, 75, 75), second];
        var split = new PlayChart(4, unsorted, allowStacks: true);
        Check(split.Lane(3).SequenceEqual([first, second, later]) && split.Lane(1).Length == 1 &&
            split.Lane(0).IsEmpty, "stable order and sample layers when constructing unsorted lanes");
        var pile = Enumerable.Repeat(new Note(3, 123, 123), 195).ToArray();
        judge = new(new PlayChart(4, pile, allowStacks: true));
        judge.Apply(new(53, 3, true));
        Check(judge.Result.Great == 195 && judge.Remaining(3).IsEmpty, "195 objects share the input grade");
        try { _ = new PlayChart(4, pile); throw new Exception("overlap outside mania accepted"); }
        catch (InvalidDataException) { }
        var chain = new PlayChart(4, Enumerable.Range(0, 4096).Select(i => new Note(0, i, i + 2)), allowStacks: true);
        foreach (int step in new[] { 1, 37, 5000 })
        {
            judge = new(chain);
            judge.Apply(new(0, 0, true));
            for (int t = step; t < chain.EndMs; t += step) judge.Advance(t);
            judge.Apply(new(chain.EndMs, 0, false));
            Check(judge.Result.Perfect == chain.Count && judge.Remaining(0).IsEmpty, "transitive overlap across frame rates");
        }
        try
        {
            _ = new PlayChart(4, Enumerable.Repeat(pile[0], 4097), allowStacks: true);
            throw new Exception("unbounded stack accepted");
        }
        catch (InvalidDataException) { }
    }

    private static async Task Sounds(PlayChart chart)
    {
        var engine = new FormatChecks.SampleClock();
        await using var audio = new AudioSession(engine);
        var play = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0));
        var path = typeof(OsuScrollChecks).Assembly.Location;
        await play.PrepareSoundsAsync(null, null, default, [path, path]);
        await play.StartAsync(false, default);
        play.Tick(engine.At(100), 1000, 0, true);
        play.Tick(engine.At(150), 1000);
        Check(engine.Gains.SequenceEqual([.3, .4]), "distinct layers once per stacked press");
        await play.StopAsync();
        await play.StartAsync(true, default);
        play.Tick(1200, 1000, 0, true);
        play.Tick(1800, 1000);
        play.Tick(2550, 1000, 0, false);
        play.Tick(2550, 1000, 0, true);
        Check(engine.Gains.SequenceEqual([.3, .4, .6, .8, .9]) && play.Judge.Result.Perfect == chart.Count,
            "re-grip and crossed heads emit each sample once");
        await play.StopAsync();
        await play.ReleaseSoundsAsync();
    }
}
