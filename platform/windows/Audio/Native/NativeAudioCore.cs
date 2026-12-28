using YokkoNeko.Core;
using System.Runtime.InteropServices;

namespace YokkoNeko.Windows.Audio.Native;

internal sealed class NativeAudioCore : IDisposable
{
    private readonly uint channels;
    private NativeAudioSafeHandle? handle;

    internal NativeAudioCore(
        uint sampleRate,
        uint channels,
        uint ringCapacityFrames,
        uint startupThresholdFrames)
    {
        NativeAudioLibrary.EnsureLoaded();
        if (NativeAudioInterop.GetAbiVersion() != NativeAudioInterop.AbiVersion)
            throw new NativeAudioException("issue.audio.abi");

        var config = new NativeAudioConfig(
            sampleRate,
            channels,
            ringCapacityFrames,
            startupThresholdFrames);
        throwForResult(
            NativeAudioInterop.Create(config, out nint nativeHandle),
            "issue.audio.op.create");

        this.channels = channels;
        handle = new NativeAudioSafeHandle(nativeHandle);
    }

    internal void FinishPcm()
        => throwForResult(NativeAudioInterop.FinishPcm(getHandle()), "issue.audio.op.finish");

    internal void Start()
        => throwForResult(NativeAudioInterop.Start(getHandle()), "issue.audio.op.start");

    internal void Pause()
        => throwForResult(NativeAudioInterop.Pause(getHandle()), "issue.audio.op.pause");

    internal void Stop()
        => throwForResult(NativeAudioInterop.Stop(getHandle()), "issue.audio.op.stop");

    internal unsafe uint Submit(ReadOnlySpan<float> interleavedSamples)
    {
        if (interleavedSamples.Length == 0)
            return 0;

        if (channels == 0 || interleavedSamples.Length % channels != 0)
            throw new ArgumentException(
                "issue.audio.pcm",
                nameof(interleavedSamples));

        fixed (float* samples = interleavedSamples)
        {
            throwForResult(
                NativeAudioInterop.SubmitInterleavedFloat32(
                    getHandle(),
                    samples,
                    (uint)(interleavedSamples.Length / channels),
                    out uint acceptedFrames),
                "issue.audio.op.submit");
            return acceptedFrames;
        }
    }

    internal unsafe uint RegisterSample(ReadOnlySpan<float> interleavedSamples)
    {
        if (interleavedSamples.Length == 0
            || channels == 0
            || interleavedSamples.Length % channels != 0)
        {
            throw new ArgumentException(
                "issue.audio.pcm_sample",
                nameof(interleavedSamples));
        }

        fixed (float* samples = interleavedSamples)
        {
            throwForResult(
                NativeAudioInterop.RegisterSampleFloat32(
                    getHandle(),
                    samples,
                    (uint)(interleavedSamples.Length / channels),
                    out uint sampleId),
                "issue.audio.op.register");
            return sampleId;
        }
    }

    internal unsafe uint RegisterMetronomeSample(ReadOnlySpan<float> interleavedSamples)
    {
        if (interleavedSamples.Length == 0
            || channels == 0
            || interleavedSamples.Length % channels != 0)
        {
            throw new ArgumentException(
                "issue.audio.pcm_tick",
                nameof(interleavedSamples));
        }

        fixed (float* samples = interleavedSamples)
        {
            throwForResult(
                NativeAudioInterop.RegisterMetronomeSampleFloat32(
                    getHandle(),
                    samples,
                    (uint)(interleavedSamples.Length / channels),
                    out uint sampleId),
                "issue.audio.op.register_tick");
            return sampleId;
        }
    }

    internal bool TryBrake(int milliseconds)
    {
        try { return NativeAudioInterop.Brake(getHandle(), (uint)milliseconds) == NativeAudioResult.Ok; }
        catch (EntryPointNotFoundException) { return false; } // Older native package.
    }

    internal void SetEqualizer(int bassDb, int midDb, int trebleDb)
    {
        try
        {
            throwForResult(NativeAudioInterop.SetEqualizer(getHandle(), bassDb, midDb, trebleDb),
                "issue.audio.op.mix");
        }
        catch (EntryPointNotFoundException) { } // Older native packages keep the dry mix.
    }

    internal void SetMixVolumes(float music, float hitSounds, float metronome)
        => throwForResult(
            NativeAudioInterop.SetMixVolumes(
                getHandle(),
                music,
                hitSounds,
                metronome),
            "issue.audio.op.mix");

    internal void SetSamplePlaybackRate(float playbackRate)
        => throwForResult(
            NativeAudioInterop.SetSamplePlaybackRate(
                getHandle(),
                playbackRate),
            "issue.audio.op.sample_rate");

    internal void SetMusicSamplePlaybackRate(float playbackRate)
        => throwForResult(
            NativeAudioInterop.SetMusicSamplePlaybackRate(
                getHandle(),
                playbackRate),
            "issue.audio.op.music_rate");

    internal bool TriggerSample(uint sampleId, float gain = 1)
    {
        NativeAudioResult result =
            NativeAudioInterop.TriggerSampleWithGain(
                getHandle(),
                sampleId,
                gain);
        if (result is NativeAudioResult.NotReady
            or NativeAudioResult.QueueFull)
            return false;

        throwForResult(result, "issue.audio.op.sample");
        return true;
    }

    internal bool TriggerMusicSample(uint sampleId, float gain = 1)
    {
        NativeAudioResult result =
            NativeAudioInterop.TriggerMusicSampleWithGain(
                getHandle(),
                sampleId,
                gain);
        if (result is NativeAudioResult.NotReady
            or NativeAudioResult.QueueFull)
            return false;

        throwForResult(result, "issue.audio.op.music");
        return true;
    }

    internal bool SupportsSampleTriggerTelemetry =>
        NativeAudioLibrary.HasSampleTriggerTelemetry;

    internal bool TriggerSampleTraced(
        uint sampleId,
        float gain,
        long captureTimestamp,
        long timestampFrequency,
        out ulong traceId)
    {
        traceId = 0;
        if (!SupportsSampleTriggerTelemetry
            || captureTimestamp <= 0
            || timestampFrequency <= 0)
            return false;

        NativeAudioResult result = NativeAudioInterop.TriggerSampleTraced(
            getHandle(),
            sampleId,
            gain,
            (ulong)captureTimestamp,
            (ulong)timestampFrequency,
            out traceId);
        if (result is NativeAudioResult.NotReady
            or NativeAudioResult.QueueFull)
        {
            traceId = 0;
            return false;
        }

        throwForResult(result, "issue.audio.op.traced");
        return true;
    }

    internal bool TryDequeueSampleTriggerTelemetry(
        out NativeAudioSampleTriggerTelemetry telemetry)
    {
        telemetry = NativeAudioSampleTriggerTelemetry.Create();
        if (!SupportsSampleTriggerTelemetry)
            return false;

        NativeAudioResult result =
            NativeAudioInterop.TryDequeueSampleTelemetry(
                getHandle(),
                ref telemetry);
        if (result == NativeAudioResult.NotReady)
            return false;

        throwForResult(result, "issue.audio.op.read");
        return true;
    }

    internal NativeAudioSampleTelemetryStatus GetSampleTelemetryStatus()
    {
        if (!SupportsSampleTriggerTelemetry)
            return default;

        NativeAudioSampleTelemetryStatus status =
            NativeAudioSampleTelemetryStatus.Create();
        throwForResult(
            NativeAudioInterop.GetSampleTelemetryStatus(
                getHandle(),
                ref status),
            "issue.audio.op.status");
        return status;
    }

    internal uint StartLoopingSample(uint sampleId, float gain)
    {
        NativeAudioResult result =
            NativeAudioInterop.StartLoopingSample(
                getHandle(),
                sampleId,
                gain,
                out uint loopId);
        if (result is NativeAudioResult.NotReady
            or NativeAudioResult.QueueFull)
            return 0;

        throwForResult(result, "issue.audio.op.loop");
        return loopId;
    }

    internal bool StopLoopingSample(uint loopId)
    {
        NativeAudioResult result =
            NativeAudioInterop.StopLoopingSample(
                getHandle(),
                loopId);
        if (result is NativeAudioResult.NotReady
            or NativeAudioResult.QueueFull)
            return false;

        throwForResult(result, "issue.audio.op.end_loop");
        return true;
    }

    internal void ReportPresentedPosition(
        ulong presentedFramePosition,
        uint outputLatencyFrames,
        ulong observationTime100ns) =>
        throwForResult(
            NativeAudioInterop.ReportPresentedPosition(
                getHandle(),
                presentedFramePosition,
                outputLatencyFrames,
                observationTime100ns),
            "issue.audio.op.position");

    internal NativeAudioStatus GetStatus()
    {
        NativeAudioStatus status = NativeAudioStatus.Create();
        throwForResult(
            NativeAudioInterop.GetStatus(getHandle(), ref status),
            "issue.audio.op.state");
        return status;
    }

    internal NativeAudioOutputStatus OpenMobile(uint bufferFrames)
    {
        var config = new NativeAudioOutputConfig(NativeAudioBackendMode.Mobile, 0, bufferFrames);
        var info = NativeAudioOutputStatus.Create();
        var result = NativeAudioInterop.OpenMobile(getHandle(), config, ref info);
        if (result != NativeAudioResult.Ok)
            throw new NativeAudioException(Issue.With("issue.audio.output", result.Reason(),
                $"{info.BackendError}", $"{info.BackendErrorStage}"));
        return info;
    }

    internal NativeAudioOutputStatus OpenWasapi(
        NativeAudioBackendMode backend,
        string? deviceId,
        uint preferredBufferFrames,
        uint maxPeriodUs = 0,
        uint verifiedFrames = 0,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        nint nativeDeviceId = 0;
        try
        {
            if (!string.IsNullOrWhiteSpace(deviceId))
                nativeDeviceId = Marshal.StringToCoTaskMemUni(deviceId);

            var config = new NativeAudioOutputConfig(
                backend,
                nativeDeviceId,
                preferredBufferFrames);
            NativeAudioOutputStatus status = NativeAudioOutputStatus.Create();
            NativeAudioResult result;
            try
            {
                result = maxPeriodUs == 0
                    ? NativeAudioInterop.OpenWasapi(getHandle(), config, ref status)
                    : NativeAudioInterop.OpenWasapiChecked(getHandle(), config, ref status,
                        token.WaitHandle.SafeWaitHandle, maxPeriodUs, verifiedFrames);
            }
            catch (EntryPointNotFoundException) when (maxPeriodUs != 0)
            {
                // An older compatible DLL can still play shared audio.
                throw new WasapiOpenException("issue.audio.wasapi_checks", ExclusiveOutputIssue.Unavailable);
            }
            token.ThrowIfCancellationRequested();
            if (result != NativeAudioResult.Ok)
            {
                string message = Issue.With("issue.audio.open", backend.Description(), result.Reason(),
                    $"0x{status.BackendError:X8}", $"{status.BackendErrorStage}");
                if (result != NativeAudioResult.BackendUnavailable) throw new NativeAudioException(message);
                throw new WasapiOpenException(message, backend == NativeAudioBackendMode.WasapiExclusive
                    ? WasapiFailure.Classify(status.BackendError, status.BackendErrorStage)
                    : ExclusiveOutputIssue.None);
            }
            return status;
        }
        finally
        {
            if (nativeDeviceId != 0)
                Marshal.FreeCoTaskMem(nativeDeviceId);
        }
    }

    internal NativeAudioOutputStatus OpenAsio(
        string? deviceId,
        uint preferredBufferFrames)
    {
        nint nativeDeviceId = 0;
        try
        {
            if (!string.IsNullOrWhiteSpace(deviceId))
                nativeDeviceId = Marshal.StringToCoTaskMemUni(deviceId);

            var config = new NativeAudioOutputConfig(
                NativeAudioBackendMode.Asio,
                nativeDeviceId,
                preferredBufferFrames);
            NativeAudioOutputStatus status =
                NativeAudioOutputStatus.Create();
            NativeAudioResult result = NativeAudioInterop.OpenAsio(
                getHandle(),
                config,
                ref status);
            if (result != NativeAudioResult.Ok)
            {
                throw new NativeAudioException(
                    Issue.With("issue.audio.open", "ASIO", result.Reason(),
                        $"0x{status.BackendError:X8}", status.BackendErrorStage.ToString()));
            }
            return status;
        }
        finally
        {
            if (nativeDeviceId != 0)
                Marshal.FreeCoTaskMem(nativeDeviceId);
        }
    }

    internal void CloseOutput()
        => NativeAudioInterop.CloseOutput(getHandle());

    public void Dispose()
    {
        NativeAudioSafeHandle? current = Interlocked.Exchange(ref handle, null);
        current?.Dispose();
    }

    private NativeAudioSafeHandle getHandle()
        => handle is { IsClosed: false, IsInvalid: false } current
            ? current
            : throw new ObjectDisposedException(nameof(NativeAudioCore));

    private static void throwForResult(
        NativeAudioResult result,
        string operation)
    {
        if (result != NativeAudioResult.Ok)
            throw new NativeAudioException(
                Issue.With("issue.audio.operation", operation, result.Reason()));
    }
}

internal class NativeAudioException : Exception
{
    internal NativeAudioException(string message)
        : base(message)
    {
    }

    internal NativeAudioException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
