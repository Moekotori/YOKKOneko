using System.Diagnostics;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class ScrollClockChecks
{
    private static long Stamp(double ms) => Stopwatch.Frequency + (long)Math.Round(ms * Stopwatch.Frequency / 1000);
    private static void Near(double value, double expected, string label)
    {
        if (!double.IsFinite(value) || Math.Abs(value - expected) > .0005)
            throw new Exception($"Field clock {label}: got {value}, expected {expected}");
    }

    public static async Task Run()
    {
        await EndpointJitter();
        var clock = new Endpoint();
        await using var audio = new AudioSession(clock);
        var chart = new PlayChart(7, [new(0, 1000, 1250), new(3, 1500, 1500)]);
        var play = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0),
            new([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5), plan: new(SongMs: 27, VisualMs: 125));
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        double time = (1000 - start) / play.Rate;
        using (var driver = new RoundDriver(play, null, []))
        {
            var frame = driver.Frame;
            driver.Update(Stamp(time));
            int reads = clock.Reads;
            Near(frame.DisplayTimeMs, 875, "calibration");
            Near(frame.ScrollTimeAt(Stamp(time + 2)), 878, "draw at 1.5x");
            Near(frame.ScrollTimeAt(Stamp(time + 1)), 878, "no backwards wobble");
            Near(frame.ScrollTimeAt(Stamp(time + 40)), 887, "bounded lead on a stalled frame");
            Near(frame.JudgementTimeMs, 1000, "judge stays put");
            Near(frame.DisplayTimeMs, 875, "storyboard stays put");
            if (clock.Reads != reads || frame.Result.Count != 0 || play.Recording!.Inputs.Length != 0)
                throw new Exception("Drawing sampled the device or changed the take");
            driver.Input(new(Stamp(time + 1), 0, true));
            Near(play.Recording!.Inputs[0].TimeMs, 1001.5, "input following draw");

            clock.MaxFrames = (ulong)Math.Round((time + 21) * 48);
            driver.Update(Stamp(time + 20));
            Near(frame.ScrollTimeAt(Stamp(time + 24)), start + clock.MaxFrames / 48d * 1.5 - 125, "queued audio limit");
            clock.Valid = false;
            driver.Update(Stamp(time + 25));
            Near(frame.ScrollTimeAt(Stamp(time + 27)), frame.DisplayTimeMs, "missing correlation");
            clock.Valid = true;
            clock.MaxFrames = 480000;
            driver.Update(Stamp(time + 30));
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 256; i++)
            {
                driver.Update(Stamp(time + 30 + i * .25));
                frame.ScrollTimeAt(Stamp(time + 30.125 + i * .25));
            }
            if (bytes != GC.GetAllocatedBytesForCurrentThread())
                throw new Exception("Scroll and feedback allocated during steady draws");
            if (!driver.TryPause(Stamp(time + 100), false)) throw new Exception("Pause unavailable");
        }
        await play.StopAsync(true);
        await play.StartAsync(true, default);
        using (var driver = new RoundDriver(play, null, []))
        {
            driver.Update(Stamp(500));
            if (driver.Frame.CountdownMs <= 0) throw new Exception("Expected a frozen regrip countdown");
            Near(driver.Frame.ScrollTimeAt(Stamp(503)), driver.Frame.DisplayTimeMs, "resume countdown");
        }
        await play.StopAsync();
    }

    private static async Task EndpointJitter()
    {
        var clock = new Endpoint { ObservationMs = 100 };
        await using var audio = new AudioSession(clock);
        var play = new PlaySession(new(4, [new(0, 1000, 1000)]), audio, new("demo", 0, "", 48000, 0));
        await play.StartAsync(false, default);
        double start = play.PositionMs;
        using (var driver = new RoundDriver(play, null, []))
        {
            var frame = driver.Frame;
            driver.Update(Stamp(100));
            Near(frame.ScrollTimeAt(Stamp(101)), start + 101, "initial observation");
            clock.ObservationMs = 110;
            clock.ErrorFrames = -48;
            driver.Update(Stamp(110));
            Near(frame.JudgementTimeMs, start + 109, "unfiltered input clock");
            Near(frame.ScrollTimeAt(Stamp(111)), start + 110 + Math.Sqrt(.5), "1 ms endpoint variation");
            driver.Update(Stamp(111));
            Near(frame.ScrollTimeAt(Stamp(112)), start + 111 + Math.Sqrt(.5), "same packet at higher FPS");
            clock.ObservationMs = 120;
            clock.ErrorFrames = 192;
            driver.Update(Stamp(120));
            Near(frame.ScrollTimeAt(Stamp(121)), start + 125, "large corrections are immediate");
            clock.ObservationMs = 130;
            clock.ErrorFrames = 144;
            clock.Stream++;
            driver.Update(Stamp(130));
            Near(frame.ScrollTimeAt(Stamp(131)), start + 134, "stream change clears smoothing");
        }
        await play.StopAsync();
    }

    private sealed class Endpoint : Clock, IAudioEngine, ITimestampedAudioClock
    {
        public bool Valid = true;
        public int Reads;
        public ulong MaxFrames = 480000;
        public int ObservationMs, ErrorFrames, Stream = 1;
        AudioEngineSnapshot IAudioEngine.Snapshot
        {
            get
            {
                Reads++;
                ulong frames = (ulong)(ObservationMs * 48 + ErrorFrames);
                return new(Status, PlaybackTimeMilliseconds,
                    Valid ? new(frames, MaxFrames, 48000, Stamp(ObservationMs), Stopwatch.Frequency) : default, Stream);
            }
        }

        bool ITimestampedAudioClock.TryGetPlaybackTimeAtTimestamp(AudioEngineSnapshot sample,
            long timestamp, long frequency, out double ms)
        {
            bool valid = sample.ClockCorrelation.TryGetOutputTimeAtTimestamp(timestamp, frequency, out double elapsed);
            ms = sample.PlaybackTimeMilliseconds + elapsed * PlaybackRate;
            return valid;
        }
    }
}
