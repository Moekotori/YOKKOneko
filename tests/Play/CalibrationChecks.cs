using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class CalibrationChecks
{
    private sealed class LostClock : Clock, ITimestampedAudioClock
    {
        bool ITimestampedAudioClock.TryGetPlaybackTimeAtTimestamp(AudioEngineSnapshot snapshot,
            long stamp, long frequency, out double ms)
        {
            ms = 0;
            return false;
        }
    }

    private sealed class Keyboard : IRoundKeyboard
    {
        public LaneInputQueue Input { get; private set; } = null!;
        public bool Connected { get; private set; }
        public string Status => "";
        public int Begin(int[] keys, LaneInputQueue input, AlternateKey alternate = default) { Input = input; Connected = true; return 1; }
        public void End() => Connected = false;
        public void Dispose() => End();
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("tap calibration: " + message);
    }

    private static int At(int beat) => OffsetMeasurement.FirstTapMs + beat * OffsetMeasurement.IntervalMs;

    public static async Task Run()
    {
        var test = new OffsetMeasurement();
        Check(!test.Tap(At(-1)) && !test.Tap(double.NaN), "ignore count-in and bad timestamps");
        int[] errors = [17, 19, 16, -148, 19, 18, 16, 18, 21, 17, 190, 18];
        for (int i = 0; i < errors.Length; i++)
        {
            Check(test.Tap(At(i) + errors[i]) && !test.Tap(At(i) + errors[i] + 18), "one hit per beat");
            if (i < 7) Check(!test.Estimate().Stable, "too few taps");
        }
        Check(test.Estimate() is { Stable: true, Kept: 10, OffsetMs: 18 }, "median and trimmed outliers");
        var uneven = new OffsetMeasurement();
        var spam = new OffsetMeasurement();
        for (int i = 0; i < OffsetMeasurement.Beats; i++)
        {
            uneven.Tap(At(i) + (i % 2 == 0 ? 93 : -93));
            spam.Tap(At(i));
            spam.Tap(At(i) + 130);
        }
        Check(uneven.Estimate().Issue == TapIssue.Scattered && spam.Estimate().Issue == TapIssue.Repeated,
            "distinguish unstable and repeated taps");
        Check(!new OffsetMeasurement().Estimate().Stable, "empty input cannot propose zero");
        foreach (int direction in new[] { -1, 1 })
        {
            var drifting = new OffsetMeasurement();
            var precise = new OffsetMeasurement();
            for (int i = 0; i < OffsetMeasurement.Beats; i++)
            {
                if (i is 3 or 7) continue;
                drifting.Tap(At(i) + direction * (i - 5) * 4);
                precise.Tap(At(i) + direction * (i == 6 ? 120 : 12.5));
            }
            Check(drifting.Estimate().Issue == TapIssue.Drift, "low scatter can hide systematic drift");
            var estimate = precise.Estimate();
            Check(estimate is { Stable: true, Kept: 9, DeviationMs: 0 } && estimate.OffsetMs == direction * 13,
                "gaps and a stray tap preserve signed sub-millisecond timing until rounding");
        }

        var output = new AudioEngineStartRequest("", 0, "test", 48000, 256);
        var lost = new CalibrationSession(new LostClock(), null);
        await lost.StartAsync(output with { StartMilliseconds = At(0) }, .42, default);
        lost.Tap(1, 1000);
        Check(!lost.Update(2, 1000) && lost.Measurement.Hits == 0, "never substitute the frame for a missing timestamp");
        await lost.FinishAsync(default);
        var menu = new Clock();
        await using var previous = new AudioSession(menu);
        await previous.PlayAsync(output with { AudioPath = "preview", PlaybackRate = 1.2, StartMilliseconds = 3210 });
        foreach (bool paused in new[] { false, true })
        {
            if (paused) await previous.PauseAsync();
            var tones = new Clock();
            var session = new CalibrationSession(tones, previous);
            await session.StartAsync(output, .42, default);
            Check(previous.IsPaused && tones.Request is { CalibrationClicks: true, PlaybackRate: 1 } &&
                tones.MusicVolume == .42, "park preview and retain volume");
            using var keyboard = new Keyboard();
            session.Capture(keyboard, [32, 70]);
            for (int i = 0; i < OffsetMeasurement.Beats; i++)
            {
                if (!paused)
                {
                    keyboard.Input.Capture(At(i) - 11, 0, true);
                    keyboard.Input.Capture(At(i) + 40, 0, false);
                    session.Tap(At(i), 1000, 0); // duplicate Godot event
                }
                else session.Tap(At(i) - 11, 1000, 1);
            }
            Check(session.Update(9000, 1000) && session.Measurement.Estimate() is
                { Stable: true, OffsetMs: -11, Kept: 12 }, "delayed raw queue and frame input agree");
            keyboard.Input.Invalidate();
            Check(!session.Update(9001, 1000), "overflow invalidates measurement");
            session.Release();
            await session.FinishAsync(default);
            Check(!keyboard.Connected && previous.IsPaused == paused &&
                menu.Request is { AudioPath: "preview", StartMilliseconds: 3210, PlaybackRate: 1.2 },
                "restore only an initially playing preview without resetting its rate or position");
        }
        await previous.ResumeAsync();
        var interrupted = new CalibrationSession(new Clock(), previous);
        await interrupted.StartAsync(output, .42, default);
        await interrupted.FinishAsync(new CancellationToken(canceled: true));
        Check(previous.IsPaused, "focus loss must not reopen a parked endpoint in the background");
    }
}
