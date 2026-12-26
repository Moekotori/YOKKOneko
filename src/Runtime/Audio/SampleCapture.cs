namespace YokkoNeko.Runtime.Audio;

// Only manual one-shots with an enabled, capable telemetry sink carry an input
// timestamp. Background music, loops and autoplay keep the ordinary fast path.
internal readonly record struct SampleCapture(ITimestampedPreparedAudioSamplePlayback? Sink, long Timestamp, long Frequency)
{
    public bool Trigger(IPreparedAudioSamplePlayback output, PreparedAudioSampleHandle handle, double gain) =>
        Sink != null && Timestamp > 0
            ? Sink.TriggerPreparedSample(handle, gain, Timestamp, Frequency, out _)
            : output.TriggerPreparedSample(handle, gain);
}
