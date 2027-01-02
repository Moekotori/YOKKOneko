using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class HudChecks
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception("HUD: " + message);
    }

    public static async Task Run()
    {
        Performance();
        Check(DanPerformance.Fifths(17.8, .9202, 5000, 5000) == 79, "Theta mid-low at 92.02% gives Zeta mid-low");
        Check(DanPerformance.Fifths(12, .96, 300, 1000) == 60, "reference accuracy keeps the map rank");
        Check(DanPerformance.Fifths(12, 1, 1, 1000) == 60, "one hit cannot gain multiple ranks");
        Check(DanPerformance.Fifths(12, .98, 100, 100) == 64, "no prior at the last note");
        await Edges();
        Console.WriteLine("HUD timed stars, performance, playback UR, input history and replay seek passed");
    }

    private static void Performance()
    {
        var notes = Enumerable.Range(0, 2400).Select(i => new Note(i % 4, i * 68, i * 68 + (i % 7 == 0 ? 120 : 0))).ToArray();
        var chart = new PlayChart(4, notes);
        var mods = ManiaModSet.Empty;
        var pp = new ManiaPerformance(chart, mods);
        foreach (int count in new[] { 2, 4, 12, 193, 581, 2201, 2400 })
        {
            var prefix = new PlayChart(4, notes[..count]);
            double reference = ChartDifficulty.Calculate(prefix, mods, algorithm: StarAlgorithm.Osu).Stars;
            Check(Math.Abs(pp.StarsAt(notes[count - 1].StartMs) - reference) < 1e-9, "current prefix matches offline mania stars");
        }
        var full = new Result(notes.Length, 0, 0, 0, notes.Length, notes.Length);
        double perfect = pp.Estimate(chart.EndMs, full);
        Check(pp.Estimate(chart.EndMs, default) == 0 && pp.Maximum(false) == perfect && perfect > 20, "empty and perfect");
        Check(pp.Estimate(chart.EndMs, new(80, 0, 0, 20, 0, 0)) == 0, "80 percent threshold");
        var great = new Result(0, notes.Length, 0, 0, notes.Length, notes.Length);
        Check(Math.Abs(pp.Estimate(chart.EndMs, great) / perfect - .6875) < 1e-8, "320-point grading");
        var easy = new ManiaPerformance(chart, new([ManiaModId.Easy, ManiaModId.NoFail]));
        Check(Math.Abs(easy.Estimate(chart.EndMs, full) / perfect - .375) < 1e-8, "EZ and NF factors");
        var roll = new Judgement(new PlayChart(4, [new(0, 500, 500), new(1, 520, 520)]));
        roll.Apply(new(495, 1, true));
        roll.Apply(new(507, 0, true));
        Check(roll.Result.Judged == 2 && roll.FurthestHeadMs == 520, "early second column cannot rewind timed PP");
    }

    private static async Task Edges()
    {
        var track = new AudioEngineStartRequest("hud", 0, "", 48000, 0);
        var chart = new PlayChart(4, [new(0, 500, 500), new(1, 500, 500), new(2, 3000, 3000)]);
        var mods = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5);
        var profile = JudgementProfile.Preset(JudgeStyle.OsuLazer);
        await using var audio = new AudioSession(new Clock());
        var session = new PlaySession(chart, audio, track, mods, profile: profile);
        session.PrepareDanMeter(null, null, default);
        await session.StartAsync(false, default);
        double start = session.PositionMs;
        long Stamp(int ms) => (long)Math.Round((ms - start) * Stopwatch.Frequency / 1500);
        using (var driver = new RoundDriver(session, null, []))
        {
            driver.Input(new(Stamp(485), 0, true));
            driver.Input(new(Stamp(486), 0, false));
            driver.Input(new(Stamp(515), 1, true));
            driver.Update(Stamp(535));
            var frame = driver.Frame;
            Check(frame.DanMeter is { Map: { Numeric: null }, EndMs: 3000 } meter &&
                meter.Density.Equals(session.NoteDensity) && frame.TotalObjects == 3, "unrated chart retains the full curve");
            Check(frame.Keys.Count == 3 && frame.Keys.ClicksPerSecond() == 2 && frame.Keys.DownMask == 2 &&
                frame.Keys.Recent(1) is { Lane: 0, Down: false }, "one sub-frame tap, one held key");
            Check(Math.Abs(frame.UnstableRate - 100) < .01, "one real-time standard deviation at 1.5x");
            Check(frame.FurthestHeadMs == 500, "PP uses the judged target, not the input timestamp");
            using var counter = new LivePerformance();
            counter.Prepare(frame.Chart, frame.Mods);
            for (int i = 0; i < 100 && counter.Read(frame) < 0; i++) await Task.Delay(1);
            Check(counter.Read(frame) >= 0 && counter.Maximum >= counter.Read(frame), "published asynchronous PP");
            driver.Update(Stamp(2000));
            Check(frame.Keys.ClicksPerSecond() == 1, "one real second excludes older presses");
            driver.Update(Stamp(2030));
            Check(frame.Keys.ClicksPerSecond() == 0 && frame.Keys.DownMask == 2, "holding does not repeat");
            driver.Update(Stamp(3300));
            Check(frame.MissMarkers == UInt128.One << 127, "last miss stays inside the graph");
        }
        await session.StopAsync();
        await session.StartAsync(false, default);
        using (var driver = new RoundDriver(session, null, []))
            Check(driver.Frame.MissMarkers == 0 && driver.Frame.Keys.Count == 0 && driver.Frame.UnstableRate == 0, "retry clears history");
        await session.StopAsync();
        PlayInput[] edges = [new(485, 0, true), new(486, 0, false), new(515, 1, true),
            new PlayInput(620, 0, false) { RegripCode = 5 }, new(870, 2, false)];
        var replay = new PlayReplay(ChartFormat.OsuMania, "hud", "", 4, profile, mods, edges, local: true);
        var watch = new PlaySession(chart, audio, track, replay: replay);
        foreach (int time in new[] { 720, 490, 900 })
        {
            await watch.SeekReplayAsync(time, default);
            using var driver = new RoundDriver(watch, null, []);
            var keys = driver.Frame.Keys;
            Check(keys.ClicksPerSecond() == (time < 515 ? 1 : 2), "seek excludes future presses and pause regrips");
            Check(keys.DownMask == (time == 720 ? 4 : 0), "seek restores physical history mask");
            await watch.StopAsync();
        }
    }
}
