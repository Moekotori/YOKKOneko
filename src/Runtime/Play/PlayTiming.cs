using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

public readonly record struct TimingSample(int Version, double Fps, double Frame95, double Frame99,
    int RawEdges, double Raw95, double Handled95, double Snapshot95, int EngineEdges, int Samples,
    double FirstEnqueue, double Enqueue95, double Callback95, int Presentations, double Presentation95,
    ulong Underruns, AudioBackendKind Backend, double PeriodMs, ExclusiveOutputIssue FallbackReason)
{
    public bool ExclusiveFallback => FallbackReason != ExclusiveOutputIssue.None;
}

// Diagnostic only. Measure real update intervals and time from raw receipt to
// the writer and the next published frame. No measurement feeds the play clock.
internal sealed class PlayTiming(long frequency, ITimestampedPreparedAudioSamplePlayback? sink)
{
    // Keep half a second at up to 8192 FPS. Uncapped outliers can wrap the
    // percentile buffer but the mean still counts the full reporting interval.
    private readonly double[] frames = new double[4096], sorted = new double[256];
    private readonly double[] inputs = new double[256], handled = new double[256];
    private readonly long[] captured = new long[256];
    private readonly double[] snapshots = new double[256];
    private readonly double[] enqueues = sink == null ? [] : new double[256];
    private readonly double[] callbacks = sink == null ? [] : new double[256];
    private readonly double[] presentations = sink == null ? [] : new double[256];
    private long previous = -1, lastReport;
    private double firstEnqueue;
    private int frameCount, rawCount, publishedCount, engineCount, sampleCount, presentationCount, version;
    private TimingSample sample;

    public SampleCapture Capture(long timestamp) => new(sink, timestamp, frequency);
    public void Raw(long timestamp, long dispatched, long completed)
    {
        int i = rawCount++ % inputs.Length;
        captured[i] = timestamp;
        inputs[i] = Math.Max(0, dispatched - timestamp) * 1000d / frequency;
        handled[i] = Math.Max(0, completed - timestamp) * 1000d / frequency;
    }
    public void Engine() => engineCount++;

    public TimingSample Frame(long timestamp, in AudioEngineSnapshot clock)
    {
        if (publishedCount != rawCount)
        {
            long published = System.Diagnostics.Stopwatch.GetTimestamp();
            // A stalled renderer may have skipped more than a window of events.
            for (int edge = Math.Max(publishedCount, rawCount - captured.Length); edge < rawCount; edge++)
            {
                int i = edge % captured.Length;
                snapshots[i] = Math.Max(0, published - captured[i]) * 1000d / frequency;
            }
            publishedCount = rawCount;
        }
        if (sink != null)
            for (int i = 0; i < 32 && sink.TryDequeueSampleTriggerTelemetry(out var trace); i++)
            {
                if (sampleCount == 0) firstEnqueue = trace.CaptureToEnqueueMilliseconds;
                int index = sampleCount++ % callbacks.Length;
                enqueues[index] = trace.CaptureToEnqueueMilliseconds;
                callbacks[index] = trace.CaptureToCallbackMilliseconds;
                if (trace.TryGetPresentationDelay(clock.ClockCorrelation, out var delay))
                    presentations[presentationCount++ % presentations.Length] = delay;
            }
        if (previous < 0) lastReport = timestamp;
        else if (timestamp <= previous) return sample;
        else frames[frameCount++ % frames.Length] = (timestamp - previous) * 1000d / frequency;
        previous = timestamp;
        long elapsed = timestamp - lastReport;
        if (frameCount == 0 || elapsed < frequency / 2) return sample;
        double fps = frameCount * (double)frequency / elapsed;
        var window = frames.AsSpan(0, Math.Min(frameCount, frames.Length));
        window.Sort();
        frameCount = 0;
        lastReport = timestamp;
        sample = new(++version, fps, Percentile(window, 95), Percentile(window, 99), rawCount,
            P95(inputs, rawCount), P95(handled, rawCount), P95(snapshots, rawCount), engineCount, sampleCount,
            firstEnqueue, P95(enqueues, sampleCount), P95(callbacks, sampleCount),
            presentationCount, P95(presentations, presentationCount), clock.Status.UnderrunCount,
            clock.Status.ActiveBackend, clock.Status.SampleRate > 0
                ? clock.Status.DevicePeriodFrames * 1000d / clock.Status.SampleRate : 0,
            clock.Status.ExclusiveFallbackReason);
        return sample;
    }

    private double P95(double[] values, int count)
    {
        if (count == 0) return 0;
        var window = sorted.AsSpan(0, Math.Min(count, values.Length));
        values.AsSpan(0, window.Length).CopyTo(window);
        window.Sort();
        return Percentile(window, 95);
    }

    private static double Percentile(ReadOnlySpan<double> window, int percent) =>
        window[(window.Length * percent - 1) / 100];
}
