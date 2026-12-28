using System.Diagnostics;
using YokkoNeko.Core;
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
        Console.WriteLine("PASS: beatoraja empty keys, shared slices, release and hit lights");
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
