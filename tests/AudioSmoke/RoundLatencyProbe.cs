using System.Diagnostics;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Audio;

// Muted shared output unless a specific device is opted in to the exclusive trial.
// Feed the real queue without sending OS key events.
// A zero frame rate stalls rendering. Positive rates request snapshots without a GPU.
internal static class RoundLatencyProbe
{
    public static async Task Run(AudioSession audio, NativeAudioEngine engine, string path, int sampleRate, int fps,
        string? exclusiveDevice)
    {
        if (fps != 0 && fps is < 30 or > 1000) throw new ArgumentOutOfRangeException(nameof(fps));
        const int count = 20;
        var notes = new Note[count];
        for (int i = 0; i < count; i++)
        {
            int time = -700 + 47 * i;
            notes[i] = new(i % 4, time, time) { Sample = new() { Layer = 1 } };
        }
        var chart = new PlayChart(4, notes, samples: new(["test"], [new(0, 100, 0, 1)], []));
        string? deviceId = null;
        if (exclusiveDevice != null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(exclusiveDevice);
            deviceId = (await engine.GetOutputDevicesAsync()).Single(d => d.Backend == AudioBackendKind.SharedWasapi &&
                d.Name.Contains(exclusiveDevice, StringComparison.OrdinalIgnoreCase)).Id;
        }
        var play = new PlaySession(chart, audio, new(path, AudioBackendKind.SharedWasapi, deviceId, sampleRate, 0)
            { PreferExclusive = exclusiveDevice != null });
        await play.PrepareSoundsAsync(null, null, default, [path]);
        try
        {
            await play.StartAsync(false, default);
            if (!engine.SupportsSampleTriggerTelemetry ||
                (engine.Status.IsExclusive || engine.Status.WasapiExclusiveFallback) != (exclusiveDevice != null))
                throw new InvalidOperationException("Unexpected playback mode or missing sample telemetry.");
            using var keyboard = new Keyboard();
            using var driver = new RoundDriver(play, keyboard, [68, 70, 74, 75], true);
            // The opening silence depends on the chart. Leave one reporting
            // interval after the last tap for the writer's cumulative sample.
            double firstMs = (notes[0].StartMs - play.PositionMs) / play.Rate;
            double lastMs = (notes[^1].StartMs - play.PositionMs) / play.Rate;
            double deadlineMs = lastMs + 1000;
            long start = Stopwatch.GetTimestamp();
            driver.Update(start);
            var taps = SubmitTaps();
            if (fps > 0)
            {
                // Simulate the view on a separate thread from the producer.
                // Limit precision pacing to this short diagnostic only.
                await Task.Delay(Math.Max(0, (int)firstMs - 100));
                long next = Stopwatch.GetTimestamp();
                while (!taps.IsCompleted || driver.Frame.Timing.Samples < count)
                {
                    if (taps.IsFaulted || Stopwatch.GetElapsedTime(start).TotalMilliseconds > deadlineMs) break;
                    while (Stopwatch.GetTimestamp() < next) Thread.SpinWait(32);
                    long now = Stopwatch.GetTimestamp();
                    driver.Update(now);
                    next = Math.Max(now, next + Stopwatch.Frequency / fps);
                }
            }
            await taps;
            await Task.Delay(60);
            var pending = engine.SampleTriggerTelemetryStatus;
            if (fps == 0 && (driver.Frame.Result.Count != 0 || pending.PendingCount != count))
                throw new InvalidOperationException($"Expected {count} callbacks before rendering, got {pending}");
            driver.Update(Stopwatch.GetTimestamp());
            var sample = driver.Frame.Timing;
            var status = engine.Status;
            Console.WriteLine($"{status.ActiveBackend} {status.SampleRate} Hz, period={status.DevicePeriodFrames} " +
                $"fallback={status.ExclusiveFallbackReason} cadence={status.CallbackCadenceMissCount} " +
                $"explicit={status.UsesWasapiSharedExplicitPeriod} queue={status.SharedTargetFrames} " +
                $"restored={status.SharedMarginRestored} fps={fps} taps={count} " +
                $"edges={sample.RawEdges} samples={sample.Samples} first enqueue={sample.FirstEnqueue:F3} ms " +
                $"P95 from capture in ms: dispatch={sample.Raw95:F3} handled={sample.Handled95:F3} " +
                $"enqueue={sample.Enqueue95:F3} callback={sample.Callback95:F3} clock={sample.Presentation95:F3} " +
                $"snapshot={sample.Snapshot95:F3} " +
                $"underruns={sample.Underruns} dropped={pending.DroppedCount}");
            if (driver.Interrupted || driver.Frame.Result.Count != count || sample.RawEdges != 2 * count ||
                sample.Samples != count || sample.Presentations != count || sample.Handled95 < sample.Raw95 ||
                sample.Snapshot95 < sample.Handled95 || pending.DroppedCount != 0 ||
                sample.Enqueue95 > sample.Callback95 || sampleRate != 0 && status.SampleRate != sampleRate ||
                sample.Backend != status.ActiveBackend || sample.FallbackReason != status.ExclusiveFallbackReason ||
                sample.PeriodMs <= 0 || status.HasRepeatedCadenceMisses || status.CallbackDeadlineMissCount > 0 ||
                status.BackendOverloadCount > 0 || play.Recording!.Inputs.Length != 2 * count || sample.Underruns != 0)
                throw new InvalidOperationException("Incomplete input or sound delivery.");

            async Task SubmitTaps()
            {
                foreach (var note in notes)
                {
                    while (engine.PlaybackTimeMilliseconds < note.StartMs)
                    {
                        if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > deadlineMs)
                            throw new InvalidOperationException("Playback clock stalled");
                        await Task.Delay(2);
                    }
                    keyboard.Tap(note.Lane);
                }
            }
        }
        finally
        {
            await play.StopAsync();
            await play.ReleaseSoundsAsync();
        }
    }

    private sealed class Keyboard : IRoundKeyboard
    {
        private LaneInputQueue? queue;
        public string Status => "simulated";
        public bool Connected => queue != null;
        public int Begin(int[] keys, LaneInputQueue destination, AlternateKey alternate = default)
        {
            queue = destination;
            return (1 << keys.Length) - 1;
        }
        public void Tap(int lane)
        {
            queue!.Capture(Stopwatch.GetTimestamp(), lane, true);
            queue.Capture(Stopwatch.GetTimestamp(), lane, false);
        }
        public void End() => queue = null;
        public void Dispose() => End();
    }
}
