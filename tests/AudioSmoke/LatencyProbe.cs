using System.Diagnostics;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;
using YokkoNeko.Windows.Audio.Native;

internal static class LatencyProbe
{
    // Hardware opt-in. Each trigger uses a prepared sample, with the entire output muted.
    public static async Task Run(NativeAudioEngine engine, string[] args)
    {
        bool stress = args[0] == "--stability";
        string backing = stress ? args[3] : "";
        var mode = Enum.Parse<AudioBackendKind>(args[1], true);
        var devices = await engine.GetOutputDevicesAsync();
        var device = args[2] == "-" ? null : devices.Single(d => d.Backend == mode &&
            d.Name.Contains(args[2], StringComparison.OrdinalIgnoreCase)).Id;
        string path = Path.Combine(Path.GetTempPath(), $"neko-probe-{Guid.NewGuid():N}.wav");
        try
        {
            const int hz = 48000;
            const int length = hz / 20;
            using (var file = new BinaryWriter(File.Create(path)))
            {
                file.Write("RIFF"u8);
                file.Write(36 + length * 2);
                file.Write("WAVEfmt "u8);
                file.Write(16);
                file.Write((short)1);
                file.Write((short)1);
                file.Write(hz);
                file.Write(hz * 2);
                file.Write((short)2);
                file.Write((short)16);
                file.Write("data"u8);
                file.Write(length * 2);
                for (int i = 0; i < length; i++)
                    file.Write((short)(1000 * Math.Sin(i * 0.04)));
            }
            await engine.PrepareSamplesAsync([path]);
            if (!engine.TryGetPreparedSampleHandle(path, out var handle))
                throw new InvalidOperationException("Missing probe sample");
            foreach (string option in args.Skip(stress ? 4 : 3))
            {
                bool match = option == "auto" && mode is AudioBackendKind.SharedWasapi or AudioBackendKind.WasapiExclusive;
                int size = match ? 0 : int.Parse(option);
                int rate = !match ? hz : mode == AudioBackendKind.SharedWasapi ? 0 : NativeWasapiDevices.SharedRate(device);
                await engine.StartAsync(new(backing, mode, device, rate, size, 0));
                if (stress && engine.DurationMilliseconds < 1000)
                    throw new InvalidOperationException("Use a music file at least one second long.");
                if (!engine.SupportsSampleTriggerTelemetry || engine.Status.ActiveBackend != mode)
                    throw new InvalidOperationException("Requested backend or telemetry unavailable.");
                engine.TriggerPreparedSample(handle, 1, Stopwatch.GetTimestamp(), Stopwatch.Frequency, out _);
                await Task.Delay(mode == AudioBackendKind.WasapiExclusive ? 110 : 80);
                while (engine.TryDequeueSampleTriggerTelemetry(out _)) { }
                int count = stress ? 210 : 96;
                double priorTime = engine.PlaybackTimeMilliseconds;
                var captured = new Dictionary<ulong, long>(count);
                var presentation = new double[count];
                var delays = new double[count];
                var queued = new double[count];
                var estimates = new double[count];
                var start = engine.Snapshot;
                var baseline = start.Status;
                // De-correlate the trigger interval from common USB and engine periods.
                var random = new Random(719);
                for (int i = 0; i < count; i++)
                {
                    if (!stress || i % 7 == 0)
                    {
                        int interval = stress ? random.Next(11000, 16000) : random.Next(1700, 6200);
                        var deadline = Stopwatch.GetTimestamp() + interval * Stopwatch.Frequency / 1000000;
                        while (Stopwatch.GetTimestamp() < deadline)
                            Thread.SpinWait(16);
                        if (stress)
                        {
                            double now = engine.PlaybackTimeMilliseconds;
                            if (now <= priorTime)
                                throw new InvalidOperationException($"Playback clock stalled at {now}");
                            priorTime = now;
                        }
                    }
                    long capture = Stopwatch.GetTimestamp();
                    if (!engine.TriggerPreparedSample(handle, 1, capture, Stopwatch.Frequency, out ulong id))
                        throw new InvalidOperationException("Trigger rejected");
                    captured.Add(id, capture);
                }
                await Task.Delay(40);
                var snapshot = engine.Snapshot;
                var s = snapshot.Status;
                // Regular notifications alone do not guarantee that a device
                // is consuming a full period. Compare its progress with QPC
                // independently of the per-trigger presentation estimates.
                var firstClock = start.ClockCorrelation;
                var lastClock = snapshot.ClockCorrelation;
                double clockDrift = firstClock.IsValid && lastClock.IsValid
                    && firstClock.TimestampFrequency == lastClock.TimestampFrequency
                    ? lastClock.PresentedTimeMilliseconds - firstClock.PresentedTimeMilliseconds
                        - (lastClock.ObservationTimestamp - firstClock.ObservationTimestamp)
                            * 1000d / lastClock.TimestampFrequency
                    : double.NaN;
                for (int i = 0; i < count; i++)
                {
                    if (!engine.TryDequeueSampleTriggerTelemetry(out var trace))
                        throw new InvalidOperationException($"Missing telemetry at {i}");
                    if (!captured.Remove(trace.TraceId, out long timestamp))
                        throw new InvalidOperationException("Duplicate or unrecognised trigger");
                    // Compare frame indices against a single endpoint clock observation.
                    // No microphone or hardware loopback is implied.
                    if (!snapshot.ClockCorrelation.TryGetOutputTimeAtTimestamp(
                            timestamp, Stopwatch.Frequency, out double streamMs))
                        throw new InvalidOperationException("No device clock");
                    if (!trace.TryGetPresentationDelay(snapshot.ClockCorrelation, out presentation[i]) ||
                        Math.Abs(presentation[i] - (trace.FirstOutputFramePosition * 1000.0 / s.SampleRate - streamMs)) > .001)
                        throw new InvalidOperationException("Inconsistent capture timestamp or output clock.");
                    delays[i] = trace.CaptureToCallbackMilliseconds;
                    // Pair the two measurements before computing percentiles.
                    queued[i] = presentation[i] - delays[i];
                    estimates[i] = trace.EstimatedCaptureToPresentationMilliseconds;
                }
                if (!s.IsRunning || s.IsFaulted)
                    throw new InvalidOperationException("Endpoint stopped during probe");
                Array.Sort(delays);
                Array.Sort(presentation);
                Array.Sort(queued);
                Array.Sort(estimates);
                int median = count / 2 - 1;
                int p95 = (int)Math.Ceiling(count * 0.95) - 1;
                Console.WriteLine($"{mode} {s.SampleRate}Hz triggers={count} callbacks={s.CallbackCount - baseline.CallbackCount} request={option} buffer={s.BufferSize} period={s.DevicePeriodFrames} explicit={s.UsesWasapiSharedExplicitPeriod} " +
                    $"queue={s.SharedTargetFrames} restored={s.SharedMarginRestored} underruns={s.UnderrunCount} " +
                    $"callback p50={delays[median]:F3} p95={delays[p95]:F3} max={delays[^1]:F3} ms " +
                    $"postMix p50={queued[median]:F3} p95={queued[p95]:F3}ms " +
                    $"clock p50={presentation[median]:F3} p95={presentation[p95]:F3} max={presentation[^1]:F3}ms " +
                    $"estimated p50={estimates[median]:F3} ms device={s.EstimatedOutputLatencyMilliseconds:F3} ms " +
                    $"late={s.CallbackDeadlineMissCount-baseline.CallbackDeadlineMissCount} cadence={s.CallbackCadenceMissCount-baseline.CallbackCadenceMissCount} " +
                    $"overloads={s.BackendOverloadCount-baseline.BackendOverloadCount} " +
                    $"warmupCadence={baseline.CallbackCadenceMissCount}/{baseline.CallbackCount} " +
                    $"worstGap={s.MaxCallbackIntervalMilliseconds:F3}ms worstWork={s.MaxCallbackDurationMilliseconds:F3}ms " +
                    $"drift={clockDrift:F3}ms dropped={engine.SampleTriggerTelemetryStatus.DroppedCount}");
                if (mode == AudioBackendKind.SharedWasapi && size == 0 &&
                    (!double.IsFinite(clockDrift) || Math.Abs(clockDrift) > Math.Max(2, s.CallbackBudgetMilliseconds / 2)))
                    throw new InvalidOperationException("Shared device clock diverged from elapsed time.");
                if (stress && size == 0 && s.HasRepeatedCadenceMisses)
                    throw new InvalidOperationException("Automatic buffer has insufficient scheduling margin.");
                if (stress && (s.HasUnderrun || s.CallbackDeadlineMissCount > 0
                    || s.BackendOverloadCount > 0 || engine.SampleTriggerTelemetryStatus.DroppedCount != 0
                    || engine.PlaybackTimeMilliseconds >= engine.DurationMilliseconds))
                    throw new InvalidOperationException("Unstable stream, lost trace or premature end.");
                await engine.StopAsync();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
