using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Gameplay;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class BeatorajaFeedbackChecks
{
    private static readonly AudioEngineStartRequest Track = new("demo", 0, "", 48000, 0);
    private static readonly JudgementProfile Profile = new(JudgeStyle.Bms7, 2);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("BMS feedback: " + label);
    }

    public static async Task Run()
    {
        await Keysounds();
        await Lights();
        RatingMotion();
        Console.WriteLine("PASS: beatoraja empty keys, shared slices, release, hit lights and rating motion");
    }

    private static void RatingMotion()
    {
        var feedback = new BmsFeedback();
        BmsMotion At(double now, double hit, bool warning = false) =>
            feedback.Sample(now, hit * 1.5, now - hit, warning, false);
        Check(At(0, double.NegativeInfinity).Opacity == 0 && At(100, 100).Opacity == 1,
            "a judgement appears on its first frame");
        var peak = At(132, 100);
        Check(peak.Pulse == 1 && peak.RatingScale > peak.ComboScale && peak.ComboScale > 1,
            "single hit and combo peak");
        var before = At(170, 100);
        var after = At(170, 170);
        Check(before == after && after == At(170, 170), "a chord retriggers from the current pose");
        Check(At(202, 170).Pulse is > 0 and < .6f, "streams use a smaller pulse");
        var late = new BmsFeedback();
        late.Sample(118, 150, 18, false, false);
        Check(late.Sample(202, 255, 32, false, false) == At(202, 170), "delayed frames keep the event phase");
        Check(At(400, 170) is { Pulse: 0, Opacity: > 0 and < 1 } && At(492, 170).Opacity == 0,
            "rating settles before its exit");
        Check(At(822, 500, true).Opacity > 0 && At(940, 500, true).Opacity == 0,
            "BAD and POOR remain readable longer");
        Check(At(132, 100) == peak, "a backwards seek resets the pulse");
    }

    private static async Task Keysounds()
    {
        var engine = new FormatChecks.SampleClock();
        await using var audio = new AudioSession(engine);
        var samples = new ChartSamples(["stem", "key"], [
            new(0, 40, 0, 1, Slice: 1), new(1, 70, 0, 1), new(1, 80, 0, 1)], [])
        {
            KeyChanges = [new(0, 1400, 2)],
            Slices = [new(0, 0, 200)]
        };
        var chart = new PlayChart(7, [
            new(0, 1000, 1000) { Sample = new() { Layer = 1 } },
            new(1, 1000, 1000) { Sample = new() { Layer = 1 } },
            new(0, 2400, 2400) { Sample = new() { Layer = 3 } }
        ], samples: samples, bms: new(7, false));
        var play = new PlaySession(chart, audio, Track, profile: Profile);
        await play.PrepareSoundsAsync(null, null, default, ["stem", typeof(Clock).Assembly.Location]);
        await play.StartAsync(false, default);
        void Tap(int time, int lane = 0)
        {
            play.Tick(engine.At(time), 1000, lane, true);
            play.Tick(engine.At(time + 1), 1000, lane, false);
        }
        Tap(300);
        Tap(700);
        Check(engine.Gains.SequenceEqual([.4, .4]) && play.Judge.Result is { Count: 0, EmptyPresses: 1 },
            "free key and empty MISS both sound without consuming a note");
        play.Tick(engine.At(1000), 1000, 0, true);
        Tap(1000, 1);
        play.Tick(engine.At(1002), 1000, 0, false);
        Check(engine.Gains.Count == 3 && play.Judge.Result.Perfect == 2, "shared slice still sounds exactly once on hit");
        Tap(1100);
        Tap(1600);
        Tap(2100);
        Tap(2400);
        Tap(2900);
        Check(engine.Gains.SequenceEqual([.4, .4, .4, .4, .7, .8, .8, .8]) &&
            play.Judge.Result is { Perfect: 3, EmptyPresses: 3, Combo: 3, ExScore: 6 },
            "last hit, hidden change, empty target and later visible sound");
        await play.StopAsync();
        await play.ReleaseSoundsAsync();
    }

    private static async Task Lights()
    {
        await using var audio = new AudioSession(new Clock());
        var chart = new PlayChart(7, [new(0, 900, 900), new(1, 900, 1500), new(2, 900, 900),
            new(3, 900, 900), new(4, 900, 900)], bms: new(7, false));
        var mods = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5);
        var replay = new PlayReplay(ChartFormat.Bms, "lights", "", 7, Profile, mods,
            [new(900, 0, true), new(900, 1, true), new(900, 5, true), new(903, 0, false),
             new(906, 5, false), new(945, 2, true), new(990, 3, true), new(1125, 4, true),
             new(1500, 1, false)], local: true);
        var play = new PlaySession(chart, audio, Track, replay: replay, plan: new(VisualMs: 250));
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        using var driver = new RoundDriver(play, null, []);
        void Draw(int at) => driver.Update((long)Math.Round((at - start) * Stopwatch.Frequency / 1500));
        var frame = driver.Frame;
        Draw(960);
        Check(Math.Abs(frame.Lane(0).FlashAgeMs - 40) < .001 && Math.Abs(frame.Lane(0).ReleaseAgeMs - 38) < .001 &&
            frame.Lane(2).FlashGrade == Grade.Great && Math.Abs(frame.Lane(2).FlashAgeMs - 10) < .001,
            "independent real-time PGREAT and GREAT flashes at 1.5x");
        Check(frame.ReceptorLit(5) && double.IsPositiveInfinity(frame.Lane(5).FlashAgeMs) &&
            frame.Lane(1).Sustaining && double.IsPositiveInfinity(frame.Lane(1).FlashAgeMs),
            "empty taps and regular LN starts light the lane without a burst");
        Draw(1155);
        Check(frame.Lane(3).HitGrade == Grade.Good && frame.Lane(4).HitGrade == Grade.Ok &&
            double.IsPositiveInfinity(frame.Lane(3).FlashAgeMs) && double.IsPositiveInfinity(frame.Lane(4).FlashAgeMs),
            "GOOD and BAD keep their timing marks without a burst");
        Draw(1530);
        Check(!frame.Lane(1).Holding && Math.Abs(frame.Lane(1).FlashAgeMs - 20) < .001 &&
            frame.Lane(1).HitMs == 900, "LN flash follows settlement, timing mark remains on the head");
        await play.StopAsync();
    }
}
