namespace YokkoNeko.Runtime.Audio;

public readonly record struct AudioSampleTriggerTelemetry(
    ulong TraceId,
    uint SampleId,
    double CaptureToEnqueueMilliseconds,
    double EnqueueToCallbackMilliseconds,
    double CaptureToCallbackMilliseconds,
    double EstimatedCaptureToPresentationMilliseconds,
    ulong FirstOutputFramePosition)
{
    public long CaptureTime100ns { get; init; }

    // Project the first frame that actually contains the sample onto the
    // endpoint clock of this stream. The full buffer size is not the delay.
    public bool TryGetPresentationDelay(in AudioClockCorrelation clock, out double milliseconds)
    {
        milliseconds = 0;
        if (!clock.TryGetOutputTimeAtTimestamp(CaptureTime100ns, 10_000_000, out double position))
            return false;
        double delay = FirstOutputFramePosition * 1000d / clock.SampleRate - position;
        if (!double.IsFinite(delay) || delay < 0) return false;
        milliseconds = delay;
        return true;
    }
}

public readonly record struct AudioSampleTriggerTelemetryStatus(
    uint Capacity,
    uint PendingCount,
    ulong DroppedCount);

/// <summary>
/// Optional prepared-sample path which correlates an input capture timestamp
/// with native queue consumption and the first output buffer containing it.
/// </summary>
public interface ITimestampedPreparedAudioSamplePlayback :
    IPreparedAudioSamplePlayback
{
    bool SupportsSampleTriggerTelemetry { get; }

    bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain,
        long captureTimestamp,
        long timestampFrequency,
        out ulong traceId);

    bool TryDequeueSampleTriggerTelemetry(
        out AudioSampleTriggerTelemetry telemetry);

    AudioSampleTriggerTelemetryStatus SampleTriggerTelemetryStatus { get; }
}
