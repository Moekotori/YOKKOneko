using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class ReplayTransportChecks
{
    private static void Check(bool value, string label)
    {
        if (!value) throw new Exception("Replay controls: " + label);
    }

    private static async Task Flush(ReplayTransport controls)
    {
        if (controls.Begin() is { } move)
        {
            await move(default);
            controls.Complete();
        }
        Check(controls.Begin() == null && !controls.Busy, "transport settled");
    }

    public static async Task Run()
    {
        var chart = new PlayChart(4, [new(0, 100, 900), new(1, 100, 100), new(2, 12000, 12000)])
            { ReplayOffsetMs = 25 };
        PlayInput[] events = [new(75, 0, true), new(75, 1, true), new(200, 1, false),
            new(875, 0, false), new(11975, 2, true), new(11995, 2, false)];
        var replay = new PlayReplay(ChartFormat.OsuMania, "demo", "", 4, JudgementProfile.Default,
            ManiaModSet.Empty, events, sampleTimes: [-50, 75, 125, 200, 875, 11975, 11995]);
        var local = new PlayReplay(ChartFormat.OsuMania, "demo", "", 4, JudgementProfile.Default,
            ManiaModSet.Empty, events, local: true);
        Check(local.AdjacentFrame(75, 25, true) == 200 && local.AdjacentFrame(200, 25, false) == 75,
            "a simultaneous chord is one step, local input ignores source offset");
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var session = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0), replay: replay);
        await session.StartAsync(false, default);
        var controls = new ReplayTransport(session);
        var start = clock.Request;
        controls.SetSpeed(.75);
        controls.FastForward(true);
        await Flush(controls);
        Check(start is { DynamicPlaybackRate: true } && ReferenceEquals(clock.Request, start) &&
            clock.PlaybackRate == 1.5, "temporary fast-forward without reopening audio");
        controls.FastForward(false);
        await Flush(controls);
        Check(clock.PlaybackRate == .75 && session.ReplaySpeed == .75, "release restores speed");
        controls.Step(true);
        await Flush(controls);
        Check(controls.Paused && controls.PositionMs == -25 && !session.IsDown(0), "sample before audio zero");
        controls.Toggle();
        await Flush(controls);
        Check(clock.Request!.LeadInMilliseconds == 34 && session.CountdownMs == 0,
            "rounding 25 ms of intro silence at 0.75x must not flash a resume countdown");
        controls.Step(true);
        await Flush(controls);
        Check(controls.Paused && controls.PositionMs == 100 && session.IsDown(0) && session.IsDown(1),
            "pause on the first recorded chord");
        controls.Step(true);
        await Flush(controls);
        Check(controls.PositionMs == 150 && session.Judge.Holding(0), "stable sample without input changes");
        controls.Jump(true);
        var first = controls.Begin()!;
        Check(controls.PositionMs == 3900, "arrow jump scaled by viewing rate");
        controls.Jump(true);
        controls.Offset(-1);
        Check(controls.Begin() == null && controls.PositionMs == 6650, "accumulate while busy");
        await first(default);
        controls.Complete();
        await Flush(controls);
        Check(session.Judge.TimeMs == 6650 && !session.IsDown(0), "latest target wins");
        controls.Seek(-10);
        await Flush(controls);
        Check(session.Judge.TimeMs == 0 && session.Judge.Result.Count == 0, "rewind to start");
        controls.Seek(500);
        controls.SetSpeed(.25);
        await Flush(controls);
        Check(controls.Paused && session.Judge.Holding(0) && session.CountdownMs == 0, "slow motion while paused");
        controls.Toggle();
        await Flush(controls);
        Check(clock.PlaybackRate == .25 && session.CountdownMs == 0 && clock.Request!.StartMilliseconds == 500,
            "resume immediately at held frame");
        controls.SetSpeed(1.5);
        controls.FastForward(true);
        controls.Offset(20);
        await Flush(controls);
        Check(!controls.Paused && session.Judge.TimeMs == chart.EndMs && clock.PlaybackRate == 2,
            "playing seek clamps position and boosted rate");
        controls.FastForward(false);
        await Flush(controls);
        Check(clock.PlaybackRate == 1.5 && !session.CanRecord, "seek retains base speed, never records");
        controls.Step(true);
        await Flush(controls);
        Check(controls.PositionMs == 12020 && controls.Paused && !session.IsDown(2),
            "step to a recorded release after the final note");
        controls.Step(false);
        await Flush(controls);
        Check(controls.PositionMs == 12000 && session.IsDown(2), "return to final keydown");
        await session.StopAsync();
        await CheckFixedOutput(chart, local);
        await CheckAutoplay(chart);
    }

    private static async Task CheckAutoplay(PlayChart chart)
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var mods = new ManiaModSet([ManiaModId.Autoplay, ManiaModId.Mirror, ManiaModId.DoubleTime, ManiaModId.NoPause],
            fixedRateSpeedChange: 1.25);
        var session = new PlaySession(chart, audio, new("auto", 0, "", 48000, 0), mods, plan: new(GlobalMs: 30));
        await session.StartAsync(false, default);
        var controls = new ReplayTransport(session);
        var start = clock.Request;
        controls.SetSpeed(.5);
        await Flush(controls);
        Check(ReferenceEquals(start, clock.Request) && clock.PlaybackRate == .625 && session.Replay == null &&
            session.Recording == null && !session.CanRecord, "autoplay changes the viewing rate, never the recording");
        controls.Step(true);
        await Flush(controls);
        Check(controls.Paused && controls.PositionMs == 100 && session.IsDown(3) && session.IsDown(2),
            "generated mirrored chord uses chart time without the replay origin");
        controls.Step(true);
        await Flush(controls);
        Check(controls.PositionMs == 145 && !session.IsDown(2) && session.Judge.Holding(3),
            "step to a generated tap release inside a hold");
        controls.Jump(true);
        await Flush(controls);
        Check(controls.PositionMs == 2645 && !session.IsDown(3) && controls.Paused, "jump past a long note");
        controls.Jump(false);
        await Flush(controls);
        Check(controls.PositionMs == 145 && session.Judge.Holding(3) && session.RegripMask == 0,
            "rewind restores the generated hold without manual re-grip");
        controls.Toggle();
        await Flush(controls);
        Check(clock.Request is { StartMilliseconds: 175, LeadInMilliseconds: 0 } && session.Retries == 0 &&
            session.ReplayDensity.Span[1] > 0, "resume applies audio offset once with an input density overview");
        controls.FastForward(true);
        await Flush(controls);
        Check(clock.PlaybackRate == 1.25 && session.ReplaySpeed == .5, "autoplay boost composes with DT");
        controls.Seek(12000);
        await Flush(controls);
        controls.Step(true);
        await Flush(controls);
        Check(controls.PositionMs == 12045 && !session.IsDown(1), "reach final generated release");
        var result = session.Judge.Result;
        await session.RetryAsync(default);
        Check(session.Retries == 1 && clock.PlaybackRate == .625 && session.Judge.Result.Count == 0,
            "retry keeps the chosen speed and drops the temporary boost");
        session.Tick(clock.At(14000), 1000);
        Check(session.Finished && session.Judge.Result == result && result.Perfect == session.Judge.Total,
            "seeking and uninterrupted autoplay have identical judgements");
        await session.StopAsync();
    }

    private static async Task CheckFixedOutput(PlayChart chart, PlayReplay replay)
    {
        var clock = new Clock();
        await using var audio = new AudioSession(new FixedOutput(clock));
        var session = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0), replay: replay);
        await session.StartAsync(false, default);
        var controls = new ReplayTransport(session);
        controls.Seek(500);
        await Flush(controls);
        controls.SetSpeed(.05);
        await Flush(controls);
        Check(clock.Request is { StartMilliseconds: 500, DynamicPlaybackRate: false, PlaybackRate: .1 } &&
            session.CountdownMs == 0 && session.Judge.Holding(0), "fixed output reopens at the held frame");
        controls.Toggle();
        await Flush(controls);
        controls.Seek(500);
        Check(controls.Begin() == null && controls.Paused, "no rebuild at the same paused frame");
    }

    // Keep the test clock but expose no live rate control.
    private sealed class FixedOutput(Clock clock) : IAudioEngine
    {
        public AudioEngineStatus Status => clock.Status;
        public double PlaybackTimeMilliseconds => clock.PlaybackTimeMilliseconds;
        public double DurationMilliseconds => clock.DurationMilliseconds;
        public IReadOnlyList<AudioBackendCapabilities> Backends => clock.Backends;
        public ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(CancellationToken token) =>
            clock.GetOutputDevicesAsync(token);
        public ValueTask StartAsync(AudioEngineStartRequest request, CancellationToken token) => clock.StartAsync(request, token);
        public ValueTask StopAsync(CancellationToken token) => clock.StopAsync(token);
        public ValueTask DisposeAsync() => clock.DisposeAsync();
    }
}
