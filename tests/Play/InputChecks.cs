using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class InputChecks
{
    private static readonly AudioEngineStartRequest Track = new("demo", 0, "", 48000, 0);
    private static long Stamp(double ms) => (long)Math.Round(ms * Stopwatch.Frequency / 1000);
    private static void Check(bool pass, string label)
    {
        if (!pass) throw new Exception("Input: " + label);
    }

    public static async Task Run()
    {
        ControllerChecks.Run();
        Probe();
        KeyExerciseChecks.Run();
        await RapidTrigger();
        await WithoutFrames();
        await BeforeDraw();
        foreach (int keys in new[] { 4, 7, 20 }) await Cadence(keys);
        await Sources();
        await BackgroundPlay();
        await OutputLoss(AudioBackendKind.WasapiExclusive, true);
        await OutputLoss(AudioBackendKind.SharedWasapi, false);
        await Feedback();
        await LaneFeedbackChecks.Run();
        await ScrollClockChecks.Run();
        await HitTimingChecks.Run();
        await Timing();
        Console.WriteLine("4K/7K/20K input, sound before rendering, snapshots, timing and replay checks passed");
    }

    private static void Probe()
    {
        using var keyboard = new Keyboard();
        using (var probe = new KeyProbe(keyboard, new int[7]))
        {
            for (int i = 0; i < 7; i++) keyboard.Push(0, i, true);
            probe.Engine(new(Stamp(.1), 0, false)); // Ignore Godot duplicates on a raw lane.
            for (int i = 0; i < 7; i++) keyboard.Push(.125, i, false);
            keyboard.Push(.25, 0, true);
            keyboard.Push(.375, 0, false);
            Check(probe.TryUpdate(Stamp(.375), out int changed) && changed == 127 &&
                probe is { Held: 0, Peak: 7, Presses: 8 } && probe.Lane(0).Gap == Stamp(.125) &&
                probe.Lane(0).Hold == Stamp(.125), "sub-frame chord and re-press intervals");
            keyboard.Push(.375, 0, true);
            keyboard.Push(1, 0, false);
            Check(probe.TryUpdate(Stamp(.5), out changed) && changed == 1 && probe.Held == 1 &&
                probe.Lane(0).ShortestGap == 0 && probe.Lane(0).Recent(0).End == -1, "zero-gap re-press");
            Check(probe.Exercises.Repeats == 2 && probe.Progress(0, Stamp(.5)).Chain == 2,
                "raw rapid repeats including a zero-tick gap");
            keyboard.Queue!.Invalidate();
            Check(!probe.TryUpdate(Stamp(1), out _), "probe must report capture loss");
        }
        Check(!keyboard.Connected, "probe must release the keyboard");
        keyboard.FailStart = true;
        using var fallback = new KeyProbe(keyboard, new int[4]);
        for (int i = 0; i < 300; i++)
        {
            fallback.Engine(new(2 * i, 0, true));
            fallback.Engine(new(2 * i, 0, true));
            fallback.Engine(new(2 * i + 1, 0, false));
        }
        Check(fallback.TryUpdate(600, out int mask) && mask == 1 && fallback.Presses == 300 &&
            fallback.Lane(0).Stored == 128 && fallback.Lane(0).Recent(0) == (598, 599) &&
            fallback.Lane(0).Recent(127) == (344, 345), "bounded fallback history and repeat filtering");
    }

    private static async Task RapidTrigger()
    {
        await using var audio = new AudioSession(new Clock());
        using var keyboard = new Keyboard();
        var chart = new PlayChart(4, [new(0, 100, 200), new(0, 210, 210)]);
        var play = new PlaySession(chart, audio, Track);
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        PlayInput[] edges = [new(100, 0, true), new(209.875, 0, false), new(210, 0, true), new(210.125, 0, false)];
        using (var driver = new RoundDriver(play, keyboard, new int[4]))
        {
            foreach (var edge in edges) keyboard.Push(zero + edge.TimeMs, edge.Lane, edge.Down);
            driver.Update(Stamp(zero + 400));
            Check(!driver.Frame.Lane(0).Down && driver.Frame.Result.Perfect == 2 &&
                play.Recording!.Inputs.SequenceEqual(edges), "rapid tap after a hold before the next frame");
        }
        await play.StopAsync();
        var replay = new PlayReplay(ChartFormat.OsuMania, "rt", "", 4, play.Profile, play.Mods,
            play.Recording!.Inputs, local: true);
        var watch = new PlaySession(chart, audio, Track, replay: replay);
        await watch.StartAsync(false, default);
        watch.Tick(Stamp(zero + 400), Stopwatch.Frequency);
        Check(watch.Judge.Result == play.Judge.Result, "rapid re-press replay parity");
        await watch.StopAsync();
    }

    private static async Task WithoutFrames()
    {
        using var hit = new AutoResetEvent(false);
        var clock = new SoundClock(hit);
        await using var audio = new AudioSession(clock);
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(0, 1080, 1080) { Sample = new() { Layer = 1 } }],
            samples: new(["hit"], [new(0, 100, 0, 1)], []));
        var play = new PlaySession(chart, audio, Track, profile: JudgementProfile.Preset(JudgeStyle.Etterna));
        await play.PrepareSoundsAsync(null, null, default, ["hit"]);
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        using var keyboard = new Keyboard();
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75]))
        {
            var before = driver.Frame.Lane(0).Visibility;
            keyboard.Push(zero + 1040, 0, true);
            Check(hit.WaitOne(500), "an accepted head must trigger sound without any frame request");
            Check(driver.Frame.Result.Count == 0 && driver.Frame.RecentTimings.IsEmpty && !before.Hidden(1),
                "old frame changed under the renderer");
            driver.Update(Stamp(zero + 1040));
            Check(driver.Frame.Lane(0).Visibility.Hidden(1) && !before.Hidden(1), "closest-note frame order");
            Check(driver.Frame.RecentTimings is [{ ErrorMs: -40, Edge: TimingEdge.Press }],
                "closest-note offset must use the selected row");
            keyboard.Push(zero + 1041, 0, false);
            keyboard.Push(zero + 1050, 0, true);
            driver.Update(Stamp(zero + 1051));
            Check(driver.Frame.Result.Count == 2 && driver.Frame.Lane(0).First == 2 && clock.Hits == 1,
                "new frame has all hits without playing sample twice");
        }
        await play.StopAsync();
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75], true))
        {
            driver.Update(Stamp(zero + 100));
            keyboard.Push(zero + 1080, 0, true);
            Check(hit.WaitOne(500), "measured sample must also trigger without a frame");
            driver.Update(Stamp(zero + 1100));
            Check(clock.Captured == Stamp(zero + 1080) && clock.Hits == 2 &&
                driver.Frame.Timing is { RawEdges: 1, Samples: 1, FirstEnqueue: .25, Enqueue95: .25,
                    Callback95: 3.25, Presentations: 0 },
                "trace a manual hit once from capture through the audio callback");
        }
        await play.StopAsync();
        await play.ReleaseSoundsAsync();
    }

    private static async Task BeforeDraw()
    {
        using var hit = new AutoResetEvent(false);
        var clock = new SoundClock(hit);
        await using var audio = new AudioSession(clock);
        var chart = new PlayChart(16, [new(0, 50, 50), new(15, 100, 100), new(2, 101, 400),
            new(1, 102, 102) { Sample = new() { Layer = 1 } }],
            samples: new(["hit"], [new(0, 100, 0, 1)], []), bms: new(14, true));
        var play = new PlaySession(chart, audio, Track);
        await play.PrepareSoundsAsync(null, null, default, ["hit"]);
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        using var keyboard = new Keyboard();
        using (var driver = new RoundDriver(play, keyboard, new int[16]))
        {
            keyboard.Push(zero + 50, 0, true);
            driver.Update(Stamp(zero + 50));
            driver.Update(Stamp(zero + 99));
            var frame = driver.Frame;
            keyboard.Push(zero + 100, 0, false);
            keyboard.Push(zero + 100, 15, true);
            keyboard.Push(zero + 100.5, 15, false);
            keyboard.Push(zero + 101, 2, true);
            keyboard.Push(zero + 102, 1, true);
            Check(hit.WaitOne(500), "writer reached the last key without a frame request");
            Check(frame.ReceptorLit(0) && !frame.ReceptorLit(15), "writer changed an in-flight draw");
            driver.LatchReceptors();
            Check(!frame.ReceptorLit(0) && frame.ReceptorLit(15) && frame.ReceptorLit(2),
                "late release, top-bit tap and hold should reach this draw");
            Check(frame.Lane(0).Down && !frame.Lane(2).Holding && frame.JudgementTimeMs == 99 &&
                frame.Result.Count == 1, "light sampling must leave gameplay snapshot intact");
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 128; i++) driver.LatchReceptors();
            Check(GC.GetAllocatedBytesForCurrentThread() == allocated && frame.ReceptorLit(15),
                "redrawing a frame must preserve the flash without allocations");
            driver.Input(new(Stamp(zero + 102.5), 3, true));
            driver.LatchReceptors();
            Check(frame.ReceptorLit(3) && frame.ReceptorLit(15), "same-frame touch erased the raw tap");
            driver.Update(Stamp(zero + 103));
            Check(!frame.ReceptorLit(15) && !frame.Lane(0).Down && frame.Lane(2).Holding &&
                play.Recording!.Inputs.Length == 7 && clock.Hits == 1, "late tap flashed or played twice");
        }
        await play.StopAsync();
        await play.ReleaseSoundsAsync();
    }

    private static async Task Cadence(int keys)
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var optedIn = Track with { PreferExclusive = true };
        var notes = Enumerable.Range(0, keys).Select(i => new Note(i, 100, i == keys - 1 ? 460 : 100))
            .Append(new(0, 130, 130)).Append(new(0, 160, 160)).ToArray();
        var chart = new PlayChart(keys, notes);
        var events = notes.SelectMany(n => new PlayInput[] { new(n.StartMs + .125, n.Lane, true),
            new(n.EndMs + .625, n.Lane, false) }).OrderBy(x => x.TimeMs).ToArray();
        var profile = JudgementProfile.Preset(JudgeStyle.OsuLazer);
        var plan = new RoundPlan(GlobalMs: 15, VisualMs: 90);
        var play = new PlaySession(chart, audio, optedIn, profile: profile, plan: plan);
        using var keyboard = new Keyboard();
        foreach (double step in new[] { 1000.0 / 30, 1000.0 / 60, 1000.0 / 144, 1000.0 / 240, 1, 2000 })
        {
            await play.StartAsync(false, default);
            double zero = -play.PositionMs;
            Check(clock.Request!.PreferExclusive, "manual play keeps the exclusive preference");
            using (var driver = new RoundDriver(play, keyboard, new int[keys]))
            {
                int next = 0;
                for (double ms = zero; ms <= zero + 630 + step; ms += step)
                {
                    while (next < events.Length && zero + events[next].TimeMs <= ms)
                    {
                        var e = events[next++];
                        keyboard.Push(zero + e.TimeMs, e.Lane, e.Down);
                        keyboard.Push(zero + e.TimeMs, e.Lane, e.Down);
                    }
                    driver.Update(Stamp(ms));
                }
                Check(driver.Frame.Result.Perfect == notes.Length + 1 && !driver.Frame.Lane(keys - 1).Down,
                    $"{keys}K split hold and chord at step {step}");
                Check(driver.Frame.DisplayTimeMs == driver.Frame.JudgementTimeMs - 90, "visual delay leaked");
            }
            Check(play.Recording!.Inputs.SequenceEqual(events), "sub-frame edges and repeat filtering");
            await play.StopAsync();
        }
        var replay = new PlayReplay(ChartFormat.OsuMania, "demo", "", keys, profile,
            ManiaModSet.Empty, play.Recording!.Inputs, local: true);
        var watch = new PlaySession(chart, audio, optedIn, replay: replay, plan: plan);
        await watch.StartAsync(false, default);
        Check(!clock.Request!.PreferExclusive, "replay must not request an exclusive trial");
        using (var driver = new RoundDriver(watch, keyboard, new int[keys]))
        {
            driver.Input(new(Stamp(-watch.PositionMs), 0, true));
            driver.Update(Stamp(4000));
            Check(driver.RawMask == 0 && !keyboard.Connected && driver.Frame.Result == play.Judge.Result,
                "local replay and manual input must agree");
        }
        await watch.StopAsync();
        var auto = new PlaySession(chart, audio, optedIn, new([ManiaModId.Autoplay]));
        await auto.StartAsync(false, default);
        Check(!clock.Request!.PreferExclusive, "autoplay must not request an exclusive trial");
        await auto.StopAsync();
    }

    private static async Task Sources()
    {
        await using var audio = new AudioSession(new Clock());
        var play = new PlaySession(new(4, [new(0, 100, 600)]), audio, Track);
        using var keyboard = new Keyboard();
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75]))
        {
            keyboard.Push(zero + 100, 0, true);
            driver.Input(new(Stamp(zero + 150), 0, true));
            keyboard.Push(zero + 200, 0, false);
            driver.Update(Stamp(zero + 350));
            Check(driver.Frame.Lane(0) is { Down: true, Holding: true }, "touch still holding after raw release");
            driver.Input(new(Stamp(zero + 600), 0, false));
            Check(driver.Frame.Result.Perfect == 1 && play.Recording!.Inputs.Length == 2, "merged edges");
            keyboard.Connected = false;
            driver.Update(Stamp(zero + 700));
            Check(driver.Interrupted, "registration replaced without interruption");
        }
        await play.StopAsync();
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75]))
        {
            driver.Update(Stamp(zero + 80));
            Check(!driver.Interrupted && !driver.Frame.Lane(0).Down, "retry leaked an old edge");
            keyboard.Queue!.Invalidate();
            driver.Update(Stamp(zero + 1200));
            Check(driver.Interrupted && driver.Frame.Result.Count == 0, "loss must suspend timeouts");
        }
        await play.StopAsync();
        keyboard.FailStart = true;
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75]))
        {
            driver.Input(new(Stamp(zero + 100), 0, true));
            Check(!driver.Interrupted && driver.RawMask == 0 && driver.Frame.Lane(0).Holding,
                "failed raw setup must leave engine input available");
            Check(driver.TryPause(Stamp(zero + 200), true), "focus pause");
            driver.Input(new(Stamp(zero + 250), 0, false));
            Check(driver.Frame.Lane(0).Holding && driver.Frame.JudgementTimeMs == 200, "pause freezes the transport");
        }
        await play.StopAsync();
    }

    private static async Task BackgroundPlay()
    {
        await using var audio = new AudioSession(new Clock());
        using var keyboard = new Keyboard();
        var play = new PlaySession(new(4, [new(0, 100, 300), new(0, 550, 550)]), audio, Track);
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        using (var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75]))
        {
            keyboard.Push(zero + 100, 0, true);
            driver.Input(new(Stamp(zero + 150), 0, true));
            driver.SetInputActive(false, Stamp(zero + 300));
            driver.Input(new(Stamp(zero + 350), 0, true));
            driver.Update(Stamp(zero + 500));
            Check(!keyboard.Connected && !driver.Interrupted && !driver.Frame.Lane(0).Down &&
                driver.Frame.JudgementTimeMs == 500 && play.Recording!.Inputs.Length == 2,
                "background play releases a shared lane once and keeps the clock running");
            driver.SetInputActive(true, Stamp(zero + 510));
            keyboard.Push(zero + 550, 0, true);
            keyboard.Push(zero + 551, 0, false);
            driver.Update(Stamp(zero + 700));
            Check(driver.Frame.Result.Perfect == 2 && play.Recording!.Inputs.Length == 4,
                "raw input accepts the same key immediately after refocus");
        }
        await play.StopAsync();
    }

    private static async Task OutputLoss(AudioBackendKind backend, bool threaded)
    {
        var running = new AudioEngineStatus { ActiveBackend = backend, IsRunning = true };
        var clock = new Clock { Status = running };
        await using var audio = new AudioSession(clock);
        using var keyboard = new Keyboard();
        var play = new PlaySession(new(4, [new(0, 100, 600), new(1, 800, 800)]),
            audio, Track with { PreferExclusive = true });
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        int pauses = play.PausesLeft;
        using (var driver = new RoundDriver(play, threaded ? keyboard : null, [68, 70, 74, 75]))
        {
            driver.Input(new(Stamp(zero + 100), 0, true));
            driver.Update(Stamp(zero + 200));
            clock.Status = new() { ActiveBackend = backend, IsFaulted = true, BackendErrorStage = 15 };
            if (threaded) keyboard.Push(zero + 400, 0, false);
            driver.Update(Stamp(zero + 2000));
            clock.Status = running;
            driver.Input(new(Stamp(zero + 2050), 0, false));
            driver.Update(Stamp(zero + 2500));
            Check(driver.Interrupted && driver.OutputInterrupted && play.Judge.TimeMs == 200 &&
                play.Judge.Holding(0) && play.PausesLeft == pauses && play.Recording!.Inputs.Length == 1,
                "device loss must freeze the hold and discard later input until a new clock is installed");
        }
        await play.StopAsync();
        await play.StartAsync(true, default, resumeLeadMs: 100);
        Check(clock.Request is { StartMilliseconds: 200, PreferExclusive: true }, "resume from last good judgement");
        using (var driver = new RoundDriver(play, threaded ? keyboard : null, [68, 70, 74, 75]))
        {
            driver.Input(new(Stamp(30), 0, true));
            driver.Update(Stamp(110));
            driver.Input(new(Stamp(500), 0, false));
            driver.Input(new(Stamp(700), 1, true));
            Check(!driver.Interrupted && driver.Frame.Result.Perfect == 2, "regrip after device recovery");
        }
        await play.StopAsync();
    }

    private static async Task Feedback()
    {
        await using var audio = new AudioSession(new Clock());
        using var keyboard = new Keyboard();
        foreach (int offset in new[] { -500, 0, 500 })
        foreach (bool raw in new[] { false, true })
        {
            var play = new PlaySession(new(4, [new(0, 100, 100)]), audio, Track,
                plan: new(VisualMs: offset));
            await play.StartAsync(false, default);
            double zero = -play.PositionMs;
            using (var driver = new RoundDriver(play, raw ? keyboard : null, [68, 70, 74, 75]))
            {
                foreach (bool down in new[] { true, false })
                {
                    double time = zero + (down ? 100 : 101);
                    if (raw) keyboard.Push(time, 0, down);
                    else driver.Input(new(Stamp(time), 0, down));
                }
                driver.Update(Stamp(zero + 102));
                var frame = driver.Frame;
                Check(frame.DisplayTimeMs == 102 - offset && frame.JudgementTimeMs == 102 &&
                    frame.Lane(0).PressMs == 100 && frame.Lane(0).HitMs == 100 && frame.LastHitMs == 100,
                    "visual calibration cannot delay or skip input feedback");
                Check(!frame.Lane(0).Down && frame.ReceptorLit(0) && !frame.ReceptorLit(1),
                    "sub-frame tap should flash without extending the held state");
                driver.Update(Stamp(zero + 103));
                Check(!frame.ReceptorLit(0) && play.Recording!.Inputs.Length == 2, "one flash, no extra replay edge");
            }
            await play.StopAsync();
        }
    }

    private static async Task Timing()
    {
        var trace = new AudioSampleTriggerTelemetry(1, 1, .25, 3, 3.25, 20, 44541) { CaptureTime100ns = 9_950_000 };
        var correlation = new AudioClockCorrelation(44100, 45000, 44100, 1_000_000, 1_000_000);
        Check(trace.TryGetPresentationDelay(correlation, out double delay) && delay == 15,
            "first mixed frame and original capture use endpoint time, not configured buffer length");
        Check(!trace.TryGetPresentationDelay(default, out _) &&
            !(trace with { CaptureTime100ns = 0 }).TryGetPresentationDelay(correlation, out _) &&
            !(trace with { FirstOutputFramePosition = 10 }).TryGetPresentationDelay(correlation, out _),
            "missing and inconsistent timestamps must not produce an output estimate");
        await using var audio = new AudioSession(new Clock());
        var play = new PlaySession(new(4, [new(0, 5000, 5000)]), audio, Track);
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, null, [], true))
        {
            driver.Input(new(Stamp(100), 1, true));
            for (int i = 0; i <= 100; i++) driver.Update(Stamp(100 + i * 5));
            Check(driver.Frame.Timing is { Frame95: 5, Frame99: 5, Fps: 200, EngineEdges: 1, RawEdges: 0 },
                "timing summary");
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i <= 500; i++) driver.Update(Stamp(600 + i * .5));
            for (int i = 1; i <= 1250; i++) driver.Update(Stamp(850 + i * .2));
            Check(driver.Frame.Timing is { Frame95: .5, Frame99: .5, Fps: 3500, Version: 2 },
                "high FPS summary includes the whole half-second, without stale frames");
            for (int i = 1; i <= 1000; i++) driver.Update(Stamp(1100 + i));
            Check(driver.Frame.Timing is { Frame95: 1, Frame99: 1, Fps: 1000, Version: 4 },
                "new frame window after rate change");
            Check(GC.GetAllocatedBytesForCurrentThread() == allocated, "steady frame allocations");
        }
        await play.StopAsync();
    }

    private sealed class Keyboard : IRoundKeyboard
    {
        public bool FailStart;
        public bool Connected { get; set; }
        public string Status => Connected ? "ready" : "idle";
        public LaneInputQueue? Queue { get; private set; }
        public int Begin(int[] physicalKeys, LaneInputQueue destination, AlternateKey alternate = default)
        {
            if (FailStart) { destination.Invalidate(); return 0; }
            Connected = true;
            Queue = destination;
            return (1 << physicalKeys.Length) - 1;
        }
        public void Push(double ms, int lane, bool down) => Queue!.Capture(Stamp(ms), lane, down);
        public void End() { Queue = null; Connected = false; }
        public void Dispose() => End();
    }

    private sealed class SoundClock(AutoResetEvent hit) : Clock, ITimestampedPreparedAudioSamplePlayback
    {
        public int Hits;
        public long Captured;
        private bool ready;
        public bool SupportsSampleTriggerTelemetry => true;
        public AudioSampleTriggerTelemetryStatus SampleTriggerTelemetryStatus => default;
        public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain, long timestamp,
            long frequency, out ulong id)
        {
            Check(frequency == Stopwatch.Frequency, "capture frequency");
            Captured = timestamp;
            ready = true;
            id = 1;
            return TriggerPreparedSample(handle, gain);
        }
        public bool TryDequeueSampleTriggerTelemetry(out AudioSampleTriggerTelemetry trace)
        {
            trace = new(1, 1, .25, 3, 3.25, 12, 800);
            if (!ready) return false;
            ready = false;
            return true;
        }
        public ValueTask PrepareSamplesAsync(IReadOnlyCollection<string> paths, CancellationToken token) => default;
        public bool TryGetPreparedSampleHandle(string path, out PreparedAudioSampleHandle handle)
        {
            handle = default;
            return path == "hit";
        }
        public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain) { Hits++; return hit.Set(); }
        public bool TriggerSample(string path) => throw new NotSupportedException();
        public bool TriggerSample(string path, double gain) => throw new NotSupportedException();
        public uint StartLoopingSample(string path, double gain) => throw new NotSupportedException();
        public uint StartLoopingPreparedSample(PreparedAudioSampleHandle handle, double gain) => throw new NotSupportedException();
        public bool StopLoopingSample(uint id) => throw new NotSupportedException();
    }
}
