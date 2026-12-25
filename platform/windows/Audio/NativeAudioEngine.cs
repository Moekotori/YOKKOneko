using YokkoNeko.Windows.Audio.Decoding;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

public sealed class NativeAudioEngine :
    IAudioEngine,
    IAudioLoopingSamplePlayback,
    IPreparedAudioBusSamplePlayback,
    ITimestampedPreparedAudioSamplePlayback,
    IAudioMixControl,
    IAudioRateControl,
    ITimestampedAudioClock
{
    private const int OutputChannels = 2;
    private readonly AsioBufferPolicy asioBuffers = new();
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private readonly NativeSampleBank sampleBank = new();

    private NativeAudioCore? core;
    private DecodedAudioSource? source;
    private PcmFeeder? feeder;
    private AudioEngineStartRequest? activeRequest;
    private NativeAudioOutputStatus outputStatus;
    private AudioEngineStatus status = stoppedStatus;
    private double playbackBaseMilliseconds;
    private uint metronomeSampleId;
    private double musicVolume = 1;
    private double hitSoundVolume = 1;
    private double metronomeVolume;
    private readonly PlaybackRateTimeline rateTimeline = new();
    private long streamId;
    private bool disposed;

    public static bool IsAvailable => NativeAudioLibrary.IsAvailable;

    public static IReadOnlyList<AudioBackendCapabilities> SupportedBackends => NativeOutputDevices.SupportedBackends;

    public AudioEngineStatus Status
        => Snapshot.Status;

    public AudioEngineSnapshot Snapshot
    {
        get
        {
            NativeAudioCore? current = core;
            if (current == null)
            {
                return new AudioEngineSnapshot(
                    status,
                    playbackBaseMilliseconds);
            }

            try
            {
                NativeAudioStatus native = current.GetStatus();
                AudioClockCorrelation correlation =
                    createClockCorrelation(native);
                return new AudioEngineSnapshot(
                    status with
                    {
                        IsRunning =
                            native.State == NativeAudioState.Running && feeder?.Completion.IsFaulted != true,
                        IsFaulted =
                            native.State == NativeAudioState.Faulted || feeder?.Completion.IsFaulted == true,
                        HasUnderrun = native.UnderrunCount > 0,
                        UnderrunCount = native.UnderrunCount,
                        SharedTargetFrames = (int)native.SharedTargetFrames,
                        SharedMarginRestored = native.SharedMarginRestored != 0,
                        CallbackCount = native.CallbackCount,
                        CallbackDeadlineMissCount =
                            native.CallbackDeadlineMissCount,
                        CallbackBudgetMilliseconds =
                            native.CallbackBudgetMicroseconds / 1000.0,
                        MaxCallbackDurationMilliseconds =
                            native.CallbackMaxDurationMicroseconds / 1000.0,
                        CallbackCadenceMissCount =
                            native.CallbackCadenceMissCount,
                        MaxCallbackIntervalMilliseconds =
                            native.CallbackMaxIntervalMicroseconds / 1000.0,
                        EstimatedOutputLatencyMilliseconds =
                            native.SampleRate == 0 || native.HasPresentedPosition == 0
                                ? status.EstimatedOutputLatencyMilliseconds
                                : native.DeviceLatencyFrames * 1000.0
                                  / native.SampleRate,
                        BackendOverloadCount =
                            native.BackendOverloadCount,
                        BackendError = native.BackendError,
                        BackendErrorStage = native.BackendErrorStage,
                    },
                    scaledPlaybackTime(
                        native.PlaybackTimeMilliseconds),
                    correlation, streamId);
            }
            catch (ObjectDisposedException)
            {
                return new AudioEngineSnapshot(
                    status,
                    playbackBaseMilliseconds);
            }
        }
    }

    public double PlaybackTimeMilliseconds =>
        Snapshot.PlaybackTimeMilliseconds;

    public bool TryGetPlaybackTimeAtTimestamp(
        AudioEngineSnapshot snapshot,
        long timestamp,
        long timestampFrequency,
        out double playbackTimeMilliseconds)
    {
        if (!snapshot.Status.IsRunning || snapshot.StreamId != streamId
            || !snapshot.ClockCorrelation.TryGetOutputTimeAtTimestamp(
                timestamp,
                timestampFrequency,
                out double outputTimeMilliseconds))
        {
            playbackTimeMilliseconds = 0;
            return false;
        }

        playbackTimeMilliseconds = rateTimeline.Map(outputTimeMilliseconds);

        return true;
    }

    public double DurationMilliseconds =>
        source?.TotalTime.TotalMilliseconds ?? 0;

    public double MusicVolume => musicVolume;

    public double HitSoundVolume => hitSoundVolume;

    public double MetronomeVolume => metronomeVolume;

    public double PlaybackRate => rateTimeline.PlaybackRate;

    public IReadOnlyList<AudioBackendCapabilities> Backends
        => SupportedBackends;

    public ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(
        CancellationToken cancellationToken = default) =>
        NativeOutputDevices.GetOutputDevicesAsync(cancellationToken);

    public async ValueTask StartAsync(
        AudioEngineStartRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (NativeOutputDevices.Mobile) request = request with
        {
            PreferredBackend = AudioBackendKind.Mobile, DeviceId = null,
            PreferredSampleRate = request.PreferredSampleRate == 44100 ? 44100 : 48000
        };
        else if (request.PreferredBackend is not (AudioBackendKind.SharedWasapi
            or AudioBackendKind.WasapiExclusive or AudioBackendKind.Asio))
            throw new ArgumentOutOfRangeException(nameof(request.PreferredBackend));
        if (request.PreferredSampleRate != 0 && request.PreferredSampleRate is < 8000 or > 384000)
            throw new ArgumentOutOfRangeException(nameof(request.PreferredSampleRate));
        if (request.LeadInMilliseconds is < 0 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(request.LeadInMilliseconds));
        if (!double.IsFinite(request.StartMilliseconds) || request.StartMilliseconds < 0
            || request.StartMilliseconds > TimeSpan.MaxValue.TotalMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(request.StartMilliseconds));
        if (!IsAvailable)
            throw new PlatformNotSupportedException(
                "Native audio library unavailable or incompatible with this device.");
        if (!double.IsFinite(request.PlaybackRate)
            || request.PlaybackRate is < 0.25 or > 4)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                "Playback rate must be finite and between 0.25x and 4x.");
        }
        if (request.FixedFrequencyScale is double frequency
            && (!double.IsFinite(frequency)
                || frequency is < 0.25 or > 4))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                "Fixed frequency scale must be finite and between 0.25x and 4x.");
        }
        string? audioPath = string.IsNullOrWhiteSpace(request.AudioPath)
            ? null
            : Path.GetFullPath(request.AudioPath);
        if (audioPath != null && !File.Exists(audioPath))
            throw new FileNotFoundException("Audio file was not found.", audioPath);

        await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            throwIfDisposed();
            await stopCurrentAsync().ConfigureAwait(false);

            source = audioPath == null
                ? null
                : await Task.Run(
                    () => DecodedAudioSource.Open(
                        audioPath,
                        request.PlaybackRate,
                        request.PitchMode,
                        request.DynamicPlaybackRate,
                        request.FixedFrequencyScale,
                        request.PreferredSampleRate,
                        request.StartMilliseconds),
                    cancellationToken).ConfigureAwait(false);
            playbackBaseMilliseconds = request.StartMilliseconds;
            activeRequest = request with { AudioPath = audioPath ?? string.Empty };
            await startFromCurrentPositionAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            await stopCurrentAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            lifecycle.Release();
        }
    }

    public async ValueTask PrepareSamplesAsync(
        IReadOnlyCollection<string> samplePaths,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(samplePaths);
        await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            throwIfDisposed();
            await sampleBank.PrepareAsync(samplePaths, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lifecycle.Release();
        }
    }

    public bool TriggerSample(string samplePath)
        => TriggerSample(samplePath, 1);

    public bool TriggerSample(string samplePath, double gain)
    {
        return TryGetPreparedSampleHandle(samplePath, out var handle)
               && TriggerPreparedSample(handle, gain);
    }

    public bool TriggerSample(
        string samplePath,
        double gain,
        AudioSampleBus bus)
    {
        return TryGetPreparedSampleHandle(samplePath, out var handle)
               && TriggerPreparedSample(handle, gain, bus);
    }

    public uint StartLoopingSample(string samplePath, double gain)
    {
        return TryGetPreparedSampleHandle(samplePath, out var handle)
            ? StartLoopingPreparedSample(handle, gain)
            : 0;
    }

    public bool TryGetPreparedSampleHandle(string samplePath, out PreparedAudioSampleHandle handle) =>
        sampleBank.TryGetPreparedSampleHandle(samplePath, out handle);

    public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain) =>
        sampleBank.TriggerPreparedSample(handle, gain);

    public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain, AudioSampleBus bus) =>
        sampleBank.TriggerPreparedSample(handle, gain, bus);

    public bool SupportsSampleTriggerTelemetry => NativeSampleTelemetry.Supported;

    public bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle, double gain, long captureTimestamp,
        long timestampFrequency, out ulong traceId) =>
        sampleBank.TriggerPreparedSample(handle, gain, captureTimestamp, timestampFrequency, out traceId);

    public bool TryDequeueSampleTriggerTelemetry(out AudioSampleTriggerTelemetry telemetry) =>
        NativeSampleTelemetry.TryDequeue(core, out telemetry);

    public AudioSampleTriggerTelemetryStatus SampleTriggerTelemetryStatus =>
        NativeSampleTelemetry.GetStatus(core);

    public uint StartLoopingPreparedSample(PreparedAudioSampleHandle handle, double gain) =>
        sampleBank.StartLoopingPreparedSample(handle, gain);

    public bool StopLoopingSample(uint loopId)
    {
        if (loopId == 0 || core is not NativeAudioCore current)
            return false;

        try
        {
            return current.StopLoopingSample(loopId);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    public void SetMixVolumes(
        double musicVolume,
        double hitSoundVolume,
        double metronomeVolume)
    {
        validateVolume(musicVolume, nameof(musicVolume));
        validateVolume(hitSoundVolume, nameof(hitSoundVolume));
        validateVolume(metronomeVolume, nameof(metronomeVolume));

        this.musicVolume = musicVolume;
        this.hitSoundVolume = hitSoundVolume;
        this.metronomeVolume = metronomeVolume;
        core?.SetMixVolumes(
            (float)musicVolume,
            (float)hitSoundVolume,
            (float)metronomeVolume);
    }

    public bool TriggerMetronome()
    {
        NativeAudioCore? current = core;
        if (current == null || metronomeSampleId == 0)
            return false;

        try
        {
            return current.TriggerSample(metronomeSampleId);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    public void SetPlaybackRate(double playbackRate)
    {
        if (!double.IsFinite(playbackRate)
            || playbackRate is < 0.25 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(playbackRate));
        }
        if (activeRequest?.DynamicPlaybackRate != true)
        {
            throw new InvalidOperationException(
                "The active audio request does not allow dynamic rate changes.");
        }

        double outputTime =
            core?.GetStatus().PlaybackTimeMilliseconds ?? 0;
        rateTimeline.SetRate(outputTime, playbackRate);
        source?.SetPlaybackRate(playbackRate);
        core?.SetMusicSamplePlaybackRate((float)playbackRate);
    }

    public async ValueTask StopAsync(
        CancellationToken cancellationToken = default)
    {
        await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await stopCurrentAsync().ConfigureAwait(false);
        }
        finally
        {
            lifecycle.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed)
            return;

        await lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed)
                return;

            disposed = true;
            try
            {
                await stopCurrentAsync().ConfigureAwait(false);
            }
            finally
            {
                sampleBank.Clear();
            }
        }
        finally
        {
            lifecycle.Release();
        }
    }

    private async Task startFromCurrentPositionAsync(
        CancellationToken cancellationToken)
    {
        AudioEngineStartRequest request =
            activeRequest ?? throw new InvalidOperationException("Audio request is missing.");
        DecodedAudioSource? currentSource = source;
        int sampleRate = currentSource?.SampleRate
                         ?? (request.PreferredSampleRate > 0
                             ? request.PreferredSampleRate
                             : 48000);
        if (currentSource != null)
        {
            playbackBaseMilliseconds = currentSource.StartMilliseconds;
        }
        // Prepend silence on the producer side. Even the first note uses the device clock.
        int leadFrames = currentSource == null ? 0 : (int)Math.Round(request.LeadInMilliseconds * 0.001 * sampleRate);
        playbackBaseMilliseconds -= leadFrames * 1000.0 / sampleRate * request.PlaybackRate;
        streamId++;
        rateTimeline.Reset(
            playbackBaseMilliseconds,
            request.PlaybackRate);

        uint preferredBufferFrames = request.PreferredBufferSize <= 0
            ? 0u
            : (uint)Math.Clamp(request.PreferredBufferSize, 32, 2048);
        if (request.PreferredBackend == AudioBackendKind.Asio && preferredBufferFrames == 0)
            preferredBufferFrames = await asioBuffers.ChooseAsync(
                request.DeviceId, (uint)sampleRate, cancellationToken).ConfigureAwait(false);

        // Keep a time-based decoding reserve at high sample rates as well.
        // This queue carries only music. Prepared samples bypass it.
        uint reserve = request.DynamicPlaybackRate
            ? Math.Max(2048u, (uint)sampleRate / 25)
            : Math.Max(8192u, (uint)sampleRate / 6);
        uint ringFrames = Math.Max(reserve, preferredBufferFrames * (request.DynamicPlaybackRate ? 4u : 32u));
        uint startupFrames = Math.Max(preferredBufferFrames * 2, reserve / 2);

        core = new NativeAudioCore(
            (uint)sampleRate,
            OutputChannels,
            ringFrames,
            startupFrames);
        core.SetMixVolumes(
            (float)musicVolume,
            (float)hitSoundVolume,
            (float)metronomeVolume);
        // Song rate changes must not alter hitsound pitch or duration.
        core.SetSamplePlaybackRate(1);
        core.SetMusicSamplePlaybackRate((float)request.PlaybackRate);
        metronomeSampleId = core.RegisterMetronomeSample(
            createMetronomeClick(sampleRate));
        sampleBank.Activate(core, sampleRate, cancellationToken);

        if (currentSource == null)
        {
            core.FinishPcm();
        }
        else
        {
            feeder = new PcmFeeder(currentSource, core, leadFrames, OutputChannels);
            await feeder.Primed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        core.Start();

        // Never silently change the selected clock or its latency model.
        AudioBackendKind activeBackend = request.PreferredBackend;
        outputStatus = NativeOutputDevices.Mobile ? core.OpenMobile(preferredBufferFrames) : activeBackend == AudioBackendKind.Asio
            ? core.OpenAsio(request.DeviceId, preferredBufferFrames)
            : core.OpenWasapi(
                activeBackend == AudioBackendKind.SharedWasapi
                    ? NativeAudioBackendMode.WasapiShared
                    : NativeAudioBackendMode.WasapiExclusive,
                request.DeviceId, preferredBufferFrames);
        cancellationToken.ThrowIfCancellationRequested();

        status = new AudioEngineStatus(
                activeBackend,
                NativeOutputDevices.ResolveDeviceName(
                    request.DeviceId,
                    activeBackend),
                (int)outputStatus.SampleRate,
                (int)outputStatus.BufferFrames,
                outputStatus.SampleRate == 0
                    ? 0
                    : outputStatus.LatencyFrames * 1000.0
                      / outputStatus.SampleRate,
                !NativeOutputDevices.Mobile && activeBackend != AudioBackendKind.SharedWasapi,
                true,
                false,
                false,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0)
            {
                AutomaticAsioBuffer = activeBackend == AudioBackendKind.Asio && request.PreferredBufferSize <= 0,
                DevicePeriodFrames = (int)outputStatus.PeriodFrames,
                UsesWasapiSharedExplicitPeriod =
                    outputStatus.SharedExplicitPeriod != 0,
                WasapiSharedExplicitPeriodError =
                    outputStatus.SharedExplicitPeriodError,
            };
    }

    private async Task stopCurrentAsync()
    {
        sampleBank.Deactivate();
        streamId++;
        try
        {
            feeder?.Cancel();
            if (core != null && outputStatus.BufferFrames > 0 &&
                activeRequest is { PreferredBackend: AudioBackendKind.Asio, PreferredBufferSize: <= 0 })
                asioBuffers.Observe(activeRequest.DeviceId, outputStatus.BufferFrames, core.GetStatus());
            if (feeder != null)
                await feeder.Completion.ConfigureAwait(false);
        }
        finally
        {
            feeder?.Dispose();
            feeder = null;
            // SafeHandle destruction closes either endpoint even after a decoder failure.
            core?.Dispose();
            core = null;
            source?.Dispose();
            source = null;
            activeRequest = null;
            metronomeSampleId = 0;
            outputStatus = default;
            playbackBaseMilliseconds = 0;
            status = stoppedStatus;
            rateTimeline.Reset(0, 1);
        }
    }

    private void throwIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }

    private static float[] createMetronomeClick(int sampleRate)
    {
        int frameCount = Math.Max(1, sampleRate / 50);
        var samples = new float[frameCount * OutputChannels];
        for (int frame = 0; frame < frameCount; frame++)
        {
            double progress = frame / (double)frameCount;
            float sample = (float)(
                Math.Sin(2 * Math.PI * 1760 * frame / sampleRate)
                * Math.Pow(1 - progress, 4)
                * 0.32);
            samples[frame * OutputChannels] = sample;
            samples[frame * OutputChannels + 1] = sample;
        }

        return samples;
    }

    private static void validateVolume(double volume, string name)
    {
        if (!double.IsFinite(volume) || volume is < 0 or > 1)
            throw new ArgumentOutOfRangeException(name);
    }

    private double scaledPlaybackTime(double outputTimeMilliseconds) =>
        rateTimeline.Map(outputTimeMilliseconds);

    private static AudioClockCorrelation createClockCorrelation(
        NativeAudioStatus native)
    {
        if (native.HasPresentedPosition == 0
            || native.SampleRate == 0
            || native.PositionObservationTime100ns == 0
            || native.PositionObservationTime100ns > long.MaxValue)
        {
            return default;
        }

        return new AudioClockCorrelation(
            native.PresentedFramePosition,
            native.DeviceFramesRendered,
            (int)native.SampleRate,
            (long)native.PositionObservationTime100ns,
            10_000_000);
    }

    private static readonly AudioEngineStatus stoppedStatus = new(
        AudioBackendKind.Fallback,
        null,
        0,
        0,
        0,
        false,
        false,
        false,
        false,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0);
}
