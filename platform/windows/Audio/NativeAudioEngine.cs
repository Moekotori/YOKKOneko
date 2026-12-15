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
    private const int outputChannels = 2;
    private const int decodeBlockFrames = 4096;
    private const long maximumPreparedSampleBytes = 256L * 1024 * 1024;
    private readonly AsioBufferPolicy asioBuffers = new();
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private readonly object preparedSampleOwner = new();
    private PreparedSampleSet preparedSampleSet = PreparedSampleSet.Empty;
    private ActiveSampleSet? activeSampleSet;
    private int preparedSampleGeneration;

    private NativeAudioCore? core;
    private DecodedAudioSource? source;
    private CancellationTokenSource? feederCancellation;
    private Task? feederTask;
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

    public static IReadOnlyList<AudioBackendCapabilities> SupportedBackends
    {
        get
        {
            bool available = IsAvailable;
            bool asioAvailable = available && NativeAsioDevices.IsBackendAvailable;
            return
            [
                new(
                    AudioBackendKind.WasapiExclusive,
                    true,
                    true,
                    false,
                    "Yokko native event-driven WASAPI exclusive output.", available),
                new(
                    AudioBackendKind.SharedWasapi,
                    false,
                    false,
                    false,
                    "Yokko native WASAPI shared output.", available),
                new(
                    AudioBackendKind.Asio,
                    true,
                    true,
                    true,
                    "Yokko native output-only ASIO driver path.",
                    asioAvailable),
            ];
        }
    }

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
                            native.State == NativeAudioState.Running && feederTask?.IsFaulted != true,
                        IsFaulted =
                            native.State == NativeAudioState.Faulted || feederTask?.IsFaulted == true,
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

    public async ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run<IReadOnlyList<AudioDeviceInfo>>(
            () =>
            {
                IReadOnlyList<NativeWasapiDevice> wasapiDevices;
                NativeAudioException? wasapiFailure = null;
                try
                {
                    wasapiDevices = NativeWasapiDevices.Enumerate();
                }
                catch (NativeAudioException ex)
                {
                    wasapiFailure = ex;
                    wasapiDevices = [];
                }
                IReadOnlyList<NativeAsioDevice> asioDevices;
                try
                {
                    asioDevices = NativeAsioDevices.Enumerate();
                }
                catch (NativeAudioException)
                {
                    // Optional ASIO discovery must never hide otherwise valid
                    // Windows endpoints.
                    asioDevices = [];
                }
                if (wasapiFailure != null && asioDevices.Count == 0)
                    throw wasapiFailure;
                return wasapiDevices
                       .SelectMany(device => new[]
                       {
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.WasapiExclusive,
                               [],
                               [],
                               device.IsDefault),
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.SharedWasapi,
                               [],
                               [],
                               device.IsDefault),
                       })
                       .Concat(asioDevices.Select(device =>
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.Asio,
                               [],
                               [],
                               device.IsDefault)))
                       .ToArray();
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask StartAsync(
        AudioEngineStartRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.PreferredBackend is not (AudioBackendKind.SharedWasapi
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
                "Yokko native audio is available only on a built Windows desktop runtime.");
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
            int generation = nextPreparedSampleGeneration();
            Volatile.Write(
                ref preparedSampleSet,
                PreparedSampleSet.EmptyFor(generation));
            Volatile.Write(ref activeSampleSet, null);
            var samples = new List<PreparedSample>();
            var slotsByPath = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            long preparedBytes = 0;

            foreach (string path in samplePaths
                         .Where(static path => !string.IsNullOrWhiteSpace(path))
                         .Select(Path.GetFullPath)
                         .Where(File.Exists)
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    DecodedAudioSample sample = await Task.Run(
                        () => DecodedAudioSample.Decode(path),
                        cancellationToken).ConfigureAwait(false);
                    long sampleBytes =
                        (long)sample.Samples.Length * sizeof(float);
                    if (preparedBytes > maximumPreparedSampleBytes - sampleBytes)
                        break;

                    slotsByPath.Add(path, samples.Count);
                    samples.Add(new PreparedSample(sample));
                    preparedBytes += sampleBytes;
                }
                catch (Exception exception)
                    when (exception is not OperationCanceledException)
                {
                    // A missing, corrupt, or unsupported optional keysound must
                    // not prevent the backing track from starting.
                }
            }

            Volatile.Write(
                ref preparedSampleSet,
                new PreparedSampleSet(
                    generation,
                    slotsByPath,
                    samples.ToArray()));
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

    public bool TryGetPreparedSampleHandle(
        string samplePath,
        out PreparedAudioSampleHandle handle)
    {
        handle = default;
        if (string.IsNullOrWhiteSpace(samplePath))
            return false;

        string path;
        try
        {
            path = Path.GetFullPath(samplePath);
        }
        catch
        {
            return false;
        }

        PreparedSampleSet prepared = Volatile.Read(ref preparedSampleSet);
        if (!prepared.SlotsByPath.TryGetValue(path, out int slot))
            return false;

        handle = new PreparedAudioSampleHandle(
            preparedSampleOwner,
            prepared.Generation,
            slot);
        return true;
    }

    public bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain)
    {
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    public bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain,
        AudioSampleBus bus)
    {
        if (bus == AudioSampleBus.HitSound)
            return TriggerPreparedSample(handle, gain);
        if (bus != AudioSampleBus.Music)
            return false;

        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerMusicSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    public bool SupportsSampleTriggerTelemetry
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

    public bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain,
        long captureTimestamp,
        long timestampFrequency,
        out ulong traceId)
    {
        traceId = 0;
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerSampleTraced(
                sampleId,
                (float)gain,
                captureTimestamp,
                timestampFrequency,
                out traceId);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            traceId = 0;
            return false;
        }
    }

    public bool TryDequeueSampleTriggerTelemetry(
        out AudioSampleTriggerTelemetry telemetry)
    {
        telemetry = default;
        NativeAudioCore? current = core;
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
                native.FirstOutputFramePosition);
            return true;
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    public AudioSampleTriggerTelemetryStatus SampleTriggerTelemetryStatus
    {
        get
        {
            NativeAudioCore? current = core;
            if (current == null)
                return default;

            try
            {
                NativeAudioSampleTelemetryStatus native =
                    current.GetSampleTelemetryStatus();
                return new AudioSampleTriggerTelemetryStatus(
                    native.Capacity,
                    native.PendingCount,
                    native.DroppedCount);
            }
            catch (Exception exception)
                when (exception is ObjectDisposedException
                    or NativeAudioException)
            {
                return default;
            }
        }
    }

    public uint StartLoopingPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain)
    {
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return 0;
        }

        try
        {
            return current.StartLoopingSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return 0;
        }
    }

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

    private bool tryGetActiveSample(
        PreparedAudioSampleHandle handle,
        double gain,
        out NativeAudioCore? current,
        out uint sampleId)
    {
        current = null;
        sampleId = 0;
        if (!handle.BelongsTo(preparedSampleOwner)
            || !double.IsFinite(gain)
            || gain is < 0 or > 1)
        {
            return false;
        }

        ActiveSampleSet? active = Volatile.Read(ref activeSampleSet);
        if (active == null
            || active.Generation != handle.Generation
            || (uint)handle.Slot >= active.SampleIds.Length)
        {
            return false;
        }

        current = active.Core;
        sampleId = active.SampleIds[handle.Slot];
        return sampleId != 0;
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
                Volatile.Write(ref activeSampleSet, null);
                Volatile.Write(
                    ref preparedSampleSet,
                    PreparedSampleSet.EmptyFor(
                        nextPreparedSampleGeneration()));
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
            playbackBaseMilliseconds =
                currentSource.CurrentTime.TotalMilliseconds;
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
            outputChannels,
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
        PreparedSampleSet prepared = Volatile.Read(ref preparedSampleSet);
        var sampleIds = new uint[prepared.Samples.Length];
        long outputBytes = 0;
        for (int slot = 0; slot < prepared.Samples.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DecodedAudioSample sample = prepared.Samples[slot].Sample;
            float[] pcm = PrepareHitSampleForOutput(sample, sampleRate);
            outputBytes += (long)pcm.Length * sizeof(float);
            if (outputBytes > maximumPreparedSampleBytes)
                throw new InvalidDataException("Output keysounds exceed 256 MiB.");
            sampleIds[slot] = core.RegisterSample(pcm);
        }
        Volatile.Write(
            ref activeSampleSet,
            new ActiveSampleSet(prepared.Generation, core, sampleIds));

        if (currentSource == null)
        {
            core.FinishPcm();
        }
        else
        {
            var primed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            // Start cancellation has no ownership over playback after StartAsync returns.
            feederCancellation = new CancellationTokenSource();
            var token = feederCancellation.Token;
            var target = core;
            feederTask = Task.Run(() => feedPcmAsync(currentSource, target, primed, leadFrames, token));
            await primed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        core.Start();

        // Never silently change the selected clock or its latency model.
        AudioBackendKind activeBackend = request.PreferredBackend;
        outputStatus = activeBackend == AudioBackendKind.Asio
            ? core.OpenAsio(request.DeviceId, preferredBufferFrames)
            : core.OpenWasapi(
                activeBackend == AudioBackendKind.SharedWasapi
                    ? NativeAudioBackendMode.WasapiShared
                    : NativeAudioBackendMode.WasapiExclusive,
                request.DeviceId, preferredBufferFrames);
        cancellationToken.ThrowIfCancellationRequested();

        status = new AudioEngineStatus(
                activeBackend,
                resolveDeviceName(
                    request.DeviceId,
                    activeBackend),
                (int)outputStatus.SampleRate,
                (int)outputStatus.BufferFrames,
                outputStatus.SampleRate == 0
                    ? 0
                    : outputStatus.LatencyFrames * 1000.0
                      / outputStatus.SampleRate,
                activeBackend != AudioBackendKind.SharedWasapi,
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

    private static string resolveDeviceName(
        string? deviceId,
        AudioBackendKind backend)
    {
        if (backend != AudioBackendKind.Asio)
        {
            return string.IsNullOrWhiteSpace(deviceId)
                ? "Default Windows output"
                : deviceId;
        }

        try
        {
            IReadOnlyList<NativeAsioDevice> devices =
                NativeAsioDevices.Enumerate();
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                return devices.FirstOrDefault()?.Name
                       ?? "Default ASIO driver";
            }

            return devices.FirstOrDefault(
                       device => device.Id == deviceId)?.Name
                   ?? deviceId;
        }
        catch (NativeAudioException)
        {
            return string.IsNullOrWhiteSpace(deviceId)
                ? "Default ASIO driver"
                : deviceId;
        }
    }

    private static async Task feedPcmAsync(
        DecodedAudioSource source,
        NativeAudioCore core,
        TaskCompletionSource primed,
        int leadFrames,
        CancellationToken cancellationToken)
    {
        var samples = new float[decodeBlockFrames * outputChannels];
        int sampleCount = 0;
        int sampleOffset = 0;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (sampleOffset >= sampleCount)
                {
                    if (leadFrames > 0)
                    {
                        int frames = Math.Min(leadFrames, decodeBlockFrames);
                        sampleCount = frames * outputChannels;
                        leadFrames -= frames;
                    }
                    else sampleCount = source.Read(samples);
                    sampleOffset = 0;
                    if (sampleCount == 0)
                    {
                        core.FinishPcm();
                        primed.TrySetResult();
                        return;
                    }
                }

                uint accepted = core.Submit(samples.AsSpan(sampleOffset, sampleCount - sampleOffset));
                sampleOffset += checked((int)accepted * outputChannels);
                if (!primed.Task.IsCompleted && core.GetStatus().State == NativeAudioState.Primed)
                    primed.TrySetResult();

                if (accepted == 0)
                {
                    // Sleep only a fraction of the buffered duration, capped for prompt cancellation.
                    uint frames = core.GetStatus().BufferedFrames;
                    int delay = Math.Clamp((int)(frames * 250L / source.SampleRate), 1, 12);
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            primed.TrySetCanceled(cancellationToken);
        }
        catch (Exception exception)
        {
            primed.TrySetException(exception);
            throw;
        }
    }

    private async Task stopCurrentAsync()
    {
        Volatile.Write(ref activeSampleSet, null);
        streamId++;
        try
        {
            feederCancellation?.Cancel();
            if (core != null && outputStatus.BufferFrames > 0 &&
                activeRequest is { PreferredBackend: AudioBackendKind.Asio, PreferredBufferSize: <= 0 })
                asioBuffers.Observe(activeRequest.DeviceId, outputStatus.BufferFrames, core.GetStatus());
            if (feederTask != null)
                await feederTask.ConfigureAwait(false);
        }
        finally
        {
            feederTask = null;
            feederCancellation?.Dispose();
            feederCancellation = null;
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

    private int nextPreparedSampleGeneration()
    {
        int generation = unchecked(++preparedSampleGeneration);
        if (generation == 0)
            generation = ++preparedSampleGeneration;
        return generation;
    }

    private sealed record PreparedSample(DecodedAudioSample Sample);

    private sealed class PreparedSampleSet
    {
        internal static PreparedSampleSet Empty { get; } = EmptyFor(0);

        internal PreparedSampleSet(
            int generation,
            Dictionary<string, int> slotsByPath,
            PreparedSample[] samples)
        {
            Generation = generation;
            SlotsByPath = slotsByPath;
            Samples = samples;
        }

        internal int Generation { get; }

        internal Dictionary<string, int> SlotsByPath { get; }

        internal PreparedSample[] Samples { get; }

        internal static PreparedSampleSet EmptyFor(int generation) =>
            new(
                generation,
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                []);
    }

    private sealed record ActiveSampleSet(
        int Generation,
        NativeAudioCore Core,
        uint[] SampleIds);

    private static float[] createMetronomeClick(int sampleRate)
    {
        int frameCount = Math.Max(1, sampleRate / 50);
        var samples = new float[frameCount * outputChannels];
        for (int frame = 0; frame < frameCount; frame++)
        {
            double progress = frame / (double)frameCount;
            float sample = (float)(
                Math.Sin(2 * Math.PI * 1760 * frame / sampleRate)
                * Math.Pow(1 - progress, 4)
                * 0.32);
            samples[frame * outputChannels] = sample;
            samples[frame * outputChannels + 1] = sample;
        }

        return samples;
    }

    private static void validateVolume(double volume, string name)
    {
        if (!double.IsFinite(volume) || volume is < 0 or > 1)
            throw new ArgumentOutOfRangeException(name);
    }

    internal static float[] PrepareHitSampleForOutput(
        DecodedAudioSample sample,
        int outputSampleRate)
        => sample.GetSamplesAt(outputSampleRate);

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

    private static double toMilliseconds(ulong ticks100ns) =>
        ticks100ns / 10_000.0;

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
