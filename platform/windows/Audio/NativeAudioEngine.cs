using YokkoNeko.Windows.Audio.Decoding;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

public sealed class NativeAudioEngine :
    IAudioEngine,
    IPreviewSpectrum,
    IAudioLoopingSamplePlayback,
    IPreparedAudioBusSamplePlayback,
    ISlicedAudioSamplePlayback,
    ITimestampedPreparedAudioSamplePlayback,
    IAudioMixControl,
    IAudioEqualizer,
    IAudioBrake,
    IAudioRateControl,
    ITimestampedAudioClock
{
    private const int OutputChannels = 2;
    private readonly AsioBufferPolicy asioBuffers = new();
    private readonly WasapiPlaybackPolicy wasapi = new();
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private readonly NativeSampleBank sampleBank = new();

    private NativeAudioCore? core;
    private readonly object equalizerGate = new();
    private (int Bass, int Mid, int Treble) equalizer;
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

    public bool ReadSpectrum(Span<byte> destination)
    {
        var current = core;
        var analyzer = feeder?.Spectrum;
        if (current == null || analyzer == null) return false;
        try
        {
            // PCM is already rate converted. Index it with elapsed output time, before chart mapping.
            double elapsed = current.GetStatus().PlaybackTimeMilliseconds;
            return current == core && analyzer == feeder?.Spectrum && analyzer.Read(elapsed, destination);
        }
        catch (ObjectDisposedException) { return false; }
    }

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
            throw new ArgumentOutOfRangeException(nameof(request.PreferredBackend), "issue.audio.backend");
        if (request.PreferredSampleRate != 0 && request.PreferredSampleRate is < 8000 or > 384000)
            throw new ArgumentOutOfRangeException(nameof(request.PreferredSampleRate), "issue.audio.hz");
        if (request.LeadInMilliseconds is < 0 or > AudioEngineStartRequest.MaxLeadInMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(request.LeadInMilliseconds), "issue.audio.lead");
        if (!double.IsFinite(request.StartMilliseconds) || request.StartMilliseconds < 0
            || request.StartMilliseconds > TimeSpan.MaxValue.TotalMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(request.StartMilliseconds), "issue.audio.time");
        if (!IsAvailable)
            throw new PlatformNotSupportedException(
                "issue.audio.library");
        if (!AudioEngineStartRequest.SupportsRate(request.PlaybackRate))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                AudioEngineStartRequest.RateError);
        }
        if (request.FixedFrequencyScale is double frequency
            && (!double.IsFinite(frequency)
                || frequency is < 0.25 or > 4))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                "issue.audio.frequency");
        }
        string? audioPath = string.IsNullOrWhiteSpace(request.AudioPath)
            ? null
            : Path.GetFullPath(request.AudioPath);
        if (audioPath != null && !File.Exists(audioPath))
            throw new FileNotFoundException("issue.audio.file", audioPath);

        await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            throwIfDisposed();
            await stopCurrentAsync().ConfigureAwait(false);

            request = await wasapi.ResolveAsync(request, cancellationToken).ConfigureAwait(false);
            try
            {
                await startTrackAsync(request, audioPath, cancellationToken).ConfigureAwait(false);
            }
            catch (WasapiOpenException ex) when (ex.ExclusiveIssue != ExclusiveOutputIssue.None &&
                request is { PreferExclusive: true, PreferredBackend: AudioBackendKind.WasapiExclusive })
            {
                cancellationToken.ThrowIfCancellationRequested();
                var shared = wasapi.Reject(request, ex.ExclusiveIssue);
                if (core != null && core.GetStatus().DeviceFramesRendered == 0)
                {
                    // The driver check writes silence directly. Prepared PCM
                    // and the sample bank still start at the original frame.
                    activeRequest = shared with { AudioPath = audioPath ?? string.Empty };
                    openDevice(shared, 0, cancellationToken);
                }
                else
                {
                    // A late failure (e.g. Start after priming) needs a rewind.
                    await stopCurrentAsync().ConfigureAwait(false);
                    await startTrackAsync(shared, audioPath, cancellationToken).ConfigureAwait(false);
                }
            }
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

    public async ValueTask<PreparedAudioSampleHandle?[]> PrepareSlicesAsync(AudioSliceRequest[] requests, CancellationToken token)
    {
        await lifecycle.WaitAsync(token).ConfigureAwait(false);
        try
        {
            throwIfDisposed();
            return await Task.Run(() => sampleBank.AppendSlices(requests, token), token).ConfigureAwait(false);
        }
        finally { lifecycle.Release(); }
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

    public void SetEqualizer(int bassDb, int midDb, int trebleDb)
    {
        // Only control threads take this lock. A preview can replace its core during a drag.
        lock (equalizerGate)
        {
            core?.SetEqualizer(bassDb, midDb, trebleDb);
            equalizer = (bassDb, midDb, trebleDb);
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

    public bool TryBrake(int milliseconds) => core?.TryBrake(milliseconds) == true;

    public void SetPlaybackRate(double playbackRate)
    {
        if (!AudioEngineStartRequest.SupportsRate(playbackRate))
        {
            throw new ArgumentOutOfRangeException(nameof(playbackRate), AudioEngineStartRequest.RateError);
        }
        if (activeRequest?.DynamicPlaybackRate != true)
        {
            throw new InvalidOperationException(
                "issue.audio.request_rate");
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

    private async Task startTrackAsync(
        AudioEngineStartRequest request, string? audioPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int signalRate = request.PreferredSampleRate > 0 ? request.PreferredSampleRate : 48000;
        source = request.CalibrationClicks
            ? DecodedAudioSource.Calibration(signalRate, createMetronomeClick(signalRate))
            : audioPath == null && request.VirtualDurationMs <= 0
            ? null
            : await Task.Run(
                () => DecodedAudioSource.Open(
                    audioPath,
                    request.PlaybackRate,
                    request.PitchMode,
                    request.DynamicPlaybackRate,
                    request.FixedFrequencyScale,
                    request.PreferredSampleRate,
                    request.StartMilliseconds,
                    request.VirtualDurationMs),
                cancellationToken).ConfigureAwait(false);
        playbackBaseMilliseconds = request.StartMilliseconds;
        activeRequest = request with { AudioPath = audioPath ?? string.Empty };
        DecodedAudioSource? currentSource = source;
        int sampleRate = currentSource?.SampleRate ?? signalRate;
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

        var nextCore = new NativeAudioCore(
            (uint)sampleRate,
            OutputChannels,
            ringFrames,
            startupFrames);
        lock (equalizerGate)
        {
            core = nextCore;
            if (equalizer != default)
                core.SetEqualizer(equalizer.Bass, equalizer.Mid, equalizer.Treble);
        }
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
        NativeSampleWarmup.Prepare(this, core);

        if (currentSource == null)
        {
            core.FinishPcm();
        }
        else
        {
            feeder = new PcmFeeder(currentSource, core, leadFrames, OutputChannels,
                request.CaptureSpectrum ? new PcmSpectrum(sampleRate, ringFrames) : null);
            await feeder.Primed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        core.Start();
        openDevice(request, preferredBufferFrames, cancellationToken);
    }

    private void openDevice(AudioEngineStartRequest request, uint preferredBufferFrames, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var current = core ?? throw new InvalidOperationException("issue.audio.stream");
        AudioBackendKind activeBackend = request.PreferredBackend;
        outputStatus = activeBackend switch
        {
            AudioBackendKind.Mobile => current.OpenMobile(preferredBufferFrames),
            AudioBackendKind.Asio => current.OpenAsio(request.DeviceId, preferredBufferFrames),
            AudioBackendKind.WasapiExclusive when request.PreferExclusive =>
                wasapi.OpenChecked(current, request, cancellationToken),
            AudioBackendKind.WasapiExclusive => current.OpenWasapi(NativeAudioBackendMode.WasapiExclusive,
                request.DeviceId, preferredBufferFrames),
            AudioBackendKind.SharedWasapi => current.OpenWasapi(NativeAudioBackendMode.WasapiShared,
                request.DeviceId, preferredBufferFrames),
            _ => throw new ArgumentOutOfRangeException(nameof(request.PreferredBackend), "issue.audio.backend")
        };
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
                ExclusiveFallbackReason = wasapi.Fallback,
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
            if (core != null && outputStatus.BufferFrames > 0 &&
                activeRequest is { PreferredBackend: AudioBackendKind.WasapiExclusive, PreferExclusive: true })
                wasapi.Observe(core.GetStatus());
            if (feeder != null)
                await feeder.Completion.ConfigureAwait(false);
        }
        finally
        {
            feeder?.Dispose();
            feeder = null;
            // SafeHandle destruction closes either endpoint even after a decoder failure.
            NativeAudioCore? previous;
            lock (equalizerGate)
            {
                previous = core;
                core = null;
            }
            previous?.Dispose();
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
