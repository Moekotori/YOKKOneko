using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

internal static class NativeSampleTelemetry
{
    internal static bool Supported
    {
        get
        {
            try
            {
                return NativeAudioLibrary.HasSampleTriggerTelemetry;
            }
            catch
            {
                return false;
            }
        }
    }

    internal static bool TryDequeue(NativeAudioCore? current,
        out AudioSampleTriggerTelemetry telemetry)
    {
        telemetry = default;
        if (current == null)
            return false;

        try
        {
            if (!current.TryDequeueSampleTriggerTelemetry(
                    out NativeAudioSampleTriggerTelemetry native)
                || native.SampleRate == 0
                || native.EnqueueTime100ns < native.CaptureTime100ns
                || native.CallbackTime100ns < native.EnqueueTime100ns)
            {
                return false;
            }

            double captureToEnqueue =
                toMilliseconds(
                    native.EnqueueTime100ns - native.CaptureTime100ns);
            double enqueueToCallback =
                toMilliseconds(
                    native.CallbackTime100ns - native.EnqueueTime100ns);
            double captureToCallback =
                toMilliseconds(
                    native.CallbackTime100ns - native.CaptureTime100ns);
            double estimatedOutputLatency =
                native.EstimatedOutputLatencyFrames * 1000.0
                / native.SampleRate;
            telemetry = new AudioSampleTriggerTelemetry(
                native.TraceId,
                native.SampleId,
                captureToEnqueue,
                enqueueToCallback,
                captureToCallback,
                captureToCallback + estimatedOutputLatency,
                native.FirstOutputFramePosition)
            {
                CaptureTime100ns = native.CaptureTime100ns <= long.MaxValue ? (long)native.CaptureTime100ns : 0
            };
            return true;
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    internal static AudioSampleTriggerTelemetryStatus GetStatus(NativeAudioCore? current)
    {
        if (current == null)
            return default;

        try
        {
            var native = current.GetSampleTelemetryStatus();
            return new AudioSampleTriggerTelemetryStatus(native.Capacity, native.PendingCount, native.DroppedCount);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return default;
        }
    }

    private static double toMilliseconds(ulong ticks100ns) =>
        ticks100ns / 10_000.0;
}
