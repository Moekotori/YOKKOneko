using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class LaneFeedbackChecks
{
    private static readonly AudioEngineStartRequest Track = new("demo", 0, "", 48000, 0);
    private static readonly JudgementProfile Lazer = JudgementProfile.Preset(JudgeStyle.OsuLazer);
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("Lane feedback: " + what);
    }

    public static async Task Run()
    {
        await using var audio = new AudioSession(new Clock());
        await TapsAndTails(audio);
        await HoldContact(audio);
        await DroppedHolds(audio);
        await RateAndSeek(audio);
    }

    private static async Task TapsAndTails(AudioSession audio)
    {
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(0, 1080, 1080),
            new(1, 1100, 1600), new(2, 1800, 1800) { Kind = NoteKind.Lift }]);
        PlayInput[] edges = [new(990, 3, true), new(990.5, 3, false),
            new(1080, 0, true), new(1080.25, 0, false), new(1100, 1, true),
            new(1600, 1, false), new(1770, 2, true), new(1800, 2, false)];
        var replay = new PlayReplay(ChartFormat.OsuMania, "feedback", "", 4, Lazer, ManiaModSet.Empty, edges, local: true);
        foreach (bool watch in new[] { false, true })
        {
            var play = new PlaySession(chart, audio, Track, profile: Lazer, replay: watch ? replay : null,
                plan: new(VisualMs: -500));
            await play.StartAsync(false, default);
            double start = play.PositionMs;
            long Stamp(double time) => (long)Math.Round((time - start) * Stopwatch.Frequency / 1000);
            using var driver = new RoundDriver(play, null, []);
            int next = 0;
            var frame = driver.Frame;
            void Draw(double at)
            {
                while (!watch && next < edges.Length && edges[next].TimeMs <= at)
                {
                    var edge = edges[next++];
                    driver.Input(new(Stamp(edge.TimeMs), edge.Lane, edge.Down));
                }
                driver.Update(Stamp(at));
            }
            Draw(995);
            Check(frame.ReceptorLit(3) && frame.Lane(3) is { PressMs: 990, Down: false, ReleaseAgeMs: 4.5 } &&
                double.IsPositiveInfinity(frame.Lane(3).HitAgeMs), "an empty tap lights the key only");
            Draw(1085);
            Check(frame.Lane(0) is { HitGrade: Grade.Perfect, HitMs: 1080, HitAgeMs: 5 } &&
                frame.LastGrade == Grade.Miss && frame.Result is { Perfect: 1, Miss: 1, Combo: 0 },
                "the hit keeps its own grade even when an earlier note misses on the same edge");
            Check(!frame.ReceptorLit(3) && frame.ReceptorLit(0) && !frame.Lane(0).Down, "one draw per short tap");
            Draw(1105);
            Check(!frame.ReceptorLit(0) && frame.Lane(1) is { Sustaining: true, HitEdge: TimingEdge.Press },
                "LN head starts sustain");
            Draw(1615);
            Check(!frame.ReceptorLit(1) && frame.Lane(1) is { PressMs: 1100, HitMs: 1600, HitAgeMs: 15,
                HitEdge: TimingEdge.Tail, Sustaining: false }, "timed tail has its own flash without pressing again");
            Draw(1805);
            Check(frame.Lane(2) is { HitMs: 1800, HitEdge: TimingEdge.Lift } && frame.Keys.Count == edges.Length &&
                frame.TimingCount == 4 && (watch || play.Recording!.Inputs.SequenceEqual(edges)),
                "lift and replay leave the same edge history");
            await play.StopAsync();
        }
    }

    private static async Task HoldContact(AudioSession audio)
    {
        var chart = new PlayChart(7, [new(0, 1000, 2000), new(6, 1000, 2000) { Kind = NoteKind.Roll }]);
        foreach (var style in new[] { JudgeStyle.OsuLazer, JudgeStyle.Etterna })
        {
            var play = new PlaySession(chart, audio, Track, profile: JudgementProfile.Preset(style));
            await play.StartAsync(false, default);
            double start = play.PositionMs;
            using var driver = new RoundDriver(play, null, []);
            void Edge(int at, int lane, bool down) =>
                driver.Input(new((long)Math.Round((at - start) * Stopwatch.Frequency / 1000), lane, down));
            Edge(1000, 0, true);
            Edge(1000, 6, true);
            Edge(1050, 0, false);
            Edge(1050, 6, false);
            Check(driver.Frame.Lane(0) is { Holding: true, Sustaining: false } &&
                driver.Frame.Lane(6) is { Sustaining: true, Roll: true }, "key release dims the LN but not the roll");
            Edge(1070, 0, true);
            Edge(1080, 6, true);
            Check(driver.Frame.Lane(0) is { HitMs: 1000, Sustaining: true } &&
                driver.Frame.Lane(6).HitMs == 1080 && driver.Frame.TimingCount == 2,
                "regrip does not strike a new head, repeated roll taps still pulse");
            await play.StopAsync();
        }
    }

    private static async Task DroppedHolds(AudioSession audio)
    {
        var chart = new PlayChart(4, [new(0, 700, 700), new(0, 1000, 1500), new(1, 1000, 1700)]);
        var play = new PlaySession(chart, audio, Track, profile: Lazer);
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        long Stamp(int at) => (long)Math.Round((at - start) * Stopwatch.Frequency / 1000);
        using var driver = new RoundDriver(play, null, []);
        driver.Input(new(Stamp(700), 0, true));
        driver.Input(new(Stamp(1000), 1, true));
        driver.Update(Stamp(1300));
        Check(driver.Frame.Lane(0) is { Holding: true, Down: true, Sustaining: false, HitMs: 700 },
            "a missed head cannot borrow the previous tap's held key");
        driver.Input(new(Stamp(1480), 1, false));
        Check(driver.Frame.LastGrade == Grade.Miss && driver.Frame.Lane(1) is
            { Holding: false, Sustaining: false, HitMs: 1000, HitEdge: TimingEdge.Press, ReleaseAgeMs: 0 },
            "a missed release dims the key without creating a tail flash");
        await play.StopAsync();
    }

    private static async Task RateAndSeek(AudioSession audio)
    {
        var mods = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5);
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(1, 2000, 2000)]);
        var replay = new PlayReplay(ChartFormat.OsuMania, "feedback", "", 4, Lazer, mods,
            [new(1000, 0, true), new(1003, 0, false)], local: true);
        var play = new PlaySession(chart, audio, Track, replay: replay);
        foreach (int target in new[] { 1030, 950, 1300 })
        {
            await play.SeekReplayAsync(target, default);
            using var driver = new RoundDriver(play, null, []);
            var frame = driver.Frame;
            Check(!frame.ReceptorLit(0), "seeking cannot replay historical key lights");
            if (target == 1030)
                Check(Math.Abs(frame.Lane(0).HitAgeMs - 20) < 1e-6 && Math.Abs(frame.Lane(0).ReleaseAgeMs - 18) < 1e-6,
                    "native pulse duration uses playback time");
            if (target == 950)
                Check(double.IsNegativeInfinity(frame.Lane(0).PressMs) &&
                    double.IsNegativeInfinity(frame.Lane(0).HitMs), "rewinding clears later pulses");
            await play.StopAsync();
        }
    }
}
