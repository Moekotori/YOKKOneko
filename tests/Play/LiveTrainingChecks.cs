using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Broadcast;
using YokkoNeko.Runtime.Play;

internal static class LiveTrainingChecks
{
    private static void Expect(bool ok, string label)
    {
        if (!ok) throw new Exception("Live training: " + label);
    }

    public static async Task Run()
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var track = new AudioEngineStartRequest("demo", 0, "", 48000, 0);
        var chart = new PlayChart(7, [new(0, 100, 100), new(3, 100, 400), new(6, 100, 100),
            new(0, 250, 250), new(2, 1600, 1600)]);
        var plan = new RoundPlan { PersonalTarget = .97 };
        var play = new PlaySession(chart, audio, track, plan: plan, profile: JudgementProfile.Preset(JudgeStyle.OsuLazer));
        play.PrepareCurve(null, _ => [new(100, 150, 1)], default);
        var curve = play.Curve!;
        Expect(curve.HasSections && curve.Effective(CurveMode.Pressure) == CurveMode.Density &&
            curve.Misses.Span.Contains((byte)1) && curve.Values(CurveMode.Holds).Span.Contains((byte)100) &&
            curve.Values(CurveMode.Repeats).Span.Contains((byte)100), "density fallback and physical chart metrics");
        long Stamp(int ms) => (long)Math.Round(clock.At(ms) * (double)Stopwatch.Frequency / 1000);
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, null, []))
        {
            var frame = driver.Frame;
            Expect(frame.Target.Source == TargetSource.Personal && Math.Abs(frame.Margin - .03) < 1e-8, "personal target");
            driver.Input(new(Stamp(90), 0, true));
            driver.Input(new(Stamp(100), 3, true));
            driver.Input(new(Stamp(110), 6, true));
            driver.Input(new(Stamp(150), 0, false));
            driver.Input(new(Stamp(155), 6, false));
            driver.Input(new(Stamp(250), 0, true));
            driver.Input(new(Stamp(270), 0, false));
            driver.Input(new(Stamp(420), 3, false));
            driver.Update(Stamp(450));
            var load = frame.Keys.Load;
            Expect(load is { Left: 2, Middle: 1, Right: 1, Current: 4, Peak: 4 } &&
                load.Lane(0) == new LaneLoad(2, 2, 2), "chord, lane peak and shared centre");
            Expect(frame.Window.All is { Count: 5, Early: 1, Late: 2 } && frame.Window.Lane(6).MeanMs == 10 &&
                frame.Window.Tails.MeanMs == 20, "recent physical offsets and tails");
            driver.Update(Stamp(1090));
            Expect(load is { Current: 3, Peak: 4 } && load.Lane(0).Kps == 1, "half-open one-second window");
            driver.Update(Stamp(1400));
            Expect(load.Current == 0 && load.Peak == 4, "idle expiry");
        }
        await play.StopAsync();
        await play.RetryAsync(default);
        using (var driver = new RoundDriver(play, null, []))
        {
            var frame = driver.Frame;
            Expect(frame.Practice is { Attempts: 2, Retries: 1, PlayedMs: >= 1399, BestAccuracy: null } &&
                frame.Keys.Load.Peak == 0 && frame.Window.All.Count == 0, "partial attempts only count elapsed time");
            driver.Update(Stamp(2100));
            driver.Update(Stamp(3200));
            Expect(frame.Finished && frame.Trend.Length == 1 && frame.Practice.BestAccuracy == 0,
                "completed result visible before retry");
        }
        await play.StopAsync();
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, null, []))
            Expect(driver.Frame.Practice is { Attempts: 3, Retries: 1, BestAccuracy: 0 } &&
                driver.Frame.Trend.Length == 1, "loop counts completed attempt separately");
        await play.StopAsync();
        play.SetPractice(new(50, 600, true));
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, null, []))
        {
            Expect(driver.Frame.Practice.Attempts == 1 && !driver.Frame.Target.Active && driver.Frame.Trend.IsEmpty,
                "range reset and no full-song personal target");
            driver.Update(Stamp(220));
        }
        await play.StopAsync(true);
        await play.StartAsync(true, default);
        using (var driver = new RoundDriver(play, null, []))
            Expect(driver.Frame.Practice.Attempts == 1, "resume is not a retry");
        await play.StopAsync();

        var rules = new DanRules(DanFamily.Signicial, 9500, JudgeStyle.OsuStable, DanPause.Never) { Element = 2 };
        Expect(rules.ClearAccuracy(false) == .98 && rules.Evaluate(.97, false) == DanVerdict.Prerequisite,
            "prerequisite threshold");
        var challenge = new PlaySession(chart, audio, track, ManiaModSet.Empty.With(ManiaModId.AccuracyChallenge, true),
            plan: plan);
        await challenge.StartAsync(false, default);
        using (var driver = new RoundDriver(challenge, null, []))
            Expect(driver.Frame.Target.Source == TargetSource.Challenge, "challenge takes priority");
        await challenge.StopAsync();
        var course = new DanChallenge("Course", rules, ManiaModSet.Empty, [new(0, 1600, 5, 1, default)], Prerequisite: false);
        var dan = new PlaySession(chart, audio, track, plan: plan with { Dan = course });
        await dan.StartAsync(false, default);
        var feed = new LiveFeed();
        using (var driver = new RoundDriver(dan, null, []))
        {
            Expect(driver.Frame.Target is { Source: TargetSource.Dan, Accuracy: .98, Invalid: false },
                "course prerequisite wins over personal goal");
            feed.Begin(new("Course", "", "", "", ""));
            feed.Publish("paused", driver.Frame);
        }
        await dan.StopAsync(true);
        feed.ConfirmPause(dan.Dan!.Disqualified);
        Expect(feed.Read().Target.Invalid, "confirmed course disqualification on pause");
        await dan.StartAsync(true, default);
        using (var driver = new RoundDriver(dan, null, []))
            Expect(driver.Frame.Target.Invalid, "invalid course after resume");
        await dan.StopAsync();
        var auto = new PlaySession(chart, audio, track, ManiaModSet.Empty.With(ManiaModId.Autoplay, true), plan: plan);
        await auto.StartAsync(false, default);
        using (var driver = new RoundDriver(auto, null, []))
            Expect(!driver.Frame.Target.Active && driver.Frame.Practice.Attempts == 0 &&
                driver.Frame.HasRecordedInput && !driver.Frame.Replay, "automatic play does not train");
        await auto.StopAsync();
        var recording = new PlayReplay(ChartFormat.OsuMania, "live", "sample", 7, play.Profile, ManiaModSet.Empty,
            [new(90, 0, true), new(110, 0, false)], local: true);
        var replay = new PlaySession(chart, audio, track, replay: recording, plan: plan);
        await replay.StartAsync(false, default);
        using (var driver = new RoundDriver(replay, null, []))
        {
            driver.Update(Stamp(200));
            Expect(driver.Frame.Replay && !driver.Frame.Target.Active && driver.Frame.Practice.Attempts == 0 &&
                driver.Frame.Keys.Load.Peak == 1 && driver.Frame.Trend.IsEmpty, "replay has keys without personal trend");
        }
        await replay.StopAsync();
        await replay.SeekReplayAsync(50, default);
        using (var driver = new RoundDriver(replay, null, []))
            Expect(driver.Frame.Window.All.Count == 0 && driver.Frame.Keys.Load.Peak == 0, "seek clears future state");
        await replay.StopAsync();

        var recent = new TimingWindow();
        recent.Update([new(1, -30, Grade.Great, TimingEdge.Press, false) { Lane = 1, PlaybackErrorMs = -15 },
            new(2, 0, Grade.Perfect, TimingEdge.Press, false) { Lane = 1 },
            new(3, 15, Grade.Great, TimingEdge.Tail, false) { Lane = 2, PlaybackErrorMs = 15 },
            new(4, 220, Grade.Miss, TimingEdge.Press, false) { Lane = 2, PlaybackErrorMs = 110 }]);
        Expect(recent.All is { Count: 3, Early: 1, Late: 1, MeanMs: 0 } &&
            Math.Abs(recent.All.UnstableRate - 10 * Math.Sqrt(150)) < 1e-8 &&
            recent.Lane(1).MeanMs == -7.5 && recent.Tails.MeanMs == 15, "rate-correct timing, exacts and misses");
        recent.Update([]);
        Expect(recent.All.Count == 0 && recent.Lane(1).MeanMs == 0 && recent.Tails.Count == 0, "window clears");
        Console.WriteLine("Live training checks passed");
    }
}
