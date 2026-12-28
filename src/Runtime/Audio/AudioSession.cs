namespace YokkoNeko.Runtime.Audio;

/// <summary>
/// Single-owner transport. Await each control operation before issuing the next.
/// Positions are song milliseconds at the endpoint, never decoder read-ahead.
/// </summary>
public sealed class AudioSession(IAudioEngine engine) : IAsyncDisposable
{
    internal IAudioMixControl? Mix => engine as IAudioMixControl;
    internal IPreparedAudioSamplePlayback? Samples => engine as IPreparedAudioSamplePlayback;
    internal IAudioRateControl? Rate => engine as IAudioRateControl;
    internal bool TryBrake(int milliseconds) =>
        HasTrack && !IsPaused && engine is IAudioBrake effect && effect.TryBrake(milliseconds);
    internal ITimestampedAudioClock? Timeline => engine as ITimestampedAudioClock;
    private AudioEngineStartRequest? current;
    internal bool HasTrack => current != null;
    public bool IsPaused { get; private set; }
    public double DurationMilliseconds { get; private set; }
    public double TimeAt(AudioEngineSnapshot snapshot, long timestamp, long frequency) =>
        Timeline is { } clock &&
        clock.TryGetPlaybackTimeAtTimestamp(snapshot, timestamp, frequency, out var time)
            ? time : snapshot.PlaybackTimeMilliseconds;
    public AudioEngineSnapshot Snapshot => IsPaused
        ? new(engine.Status, current!.StartMilliseconds)
        : engine.Snapshot;

    public async ValueTask PlayAsync(AudioEngineStartRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            await engine.StartAsync(request, token).ConfigureAwait(false);
            current = request;
            DurationMilliseconds = engine.DurationMilliseconds;
            IsPaused = false;
        }
        catch
        {
            await StopAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask PauseAsync()
    {
        if (current == null || IsPaused)
            return;
        current = AtPlayhead();
        await engine.StopAsync().ConfigureAwait(false);
        IsPaused = true;
    }

    public ValueTask ResumeAsync(CancellationToken token = default) =>
        IsPaused ? PlayAsync(current!, token) : ValueTask.CompletedTask;

    public ValueTask SeekAsync(double milliseconds, CancellationToken token = default)
    {
        if (!double.IsFinite(milliseconds) || milliseconds < 0)
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "issue.audio.time");
        token.ThrowIfCancellationRequested();
        if (current == null)
            return ValueTask.CompletedTask;

        var next = AtPlayhead() with { StartMilliseconds = milliseconds };
        if (!IsPaused)
            return PlayAsync(next, token);
        current = next;
        return ValueTask.CompletedTask;
    }

    public async ValueTask SwitchOutputAsync(AudioBackendKind backend, string? deviceId,
        int sampleRate, int bufferFrames, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (current == null)
            throw new InvalidOperationException("issue.audio.inactive");

        var previous = AtPlayhead();
        var next = previous with
        {
            PreferredBackend = backend,
            DeviceId = deviceId,
            PreferredSampleRate = sampleRate,
            PreferredBufferSize = bufferFrames,
        };
        if (IsPaused)
        {
            // Keep the endpoint released until resume.
            current = next;
            return;
        }

        try
        {
            await PlayAsync(next, token).ConfigureAwait(false);
        }
        catch (Exception error) when (!token.IsCancellationRequested)
        {
            try
            {
                await PlayAsync(previous, token).ConfigureAwait(false);
            }
            catch (Exception rollback)
            {
                throw new AggregateException("issue.audio.rollback", error, rollback);
            }
            throw;
        }
    }

    private AudioEngineStartRequest AtPlayhead() => current! with
    {
        StartMilliseconds = Math.Max(0, Snapshot.PlaybackTimeMilliseconds),
        LeadInMilliseconds = 0,
        PlaybackRate = !IsPaused && engine is IAudioRateControl rate ? rate.PlaybackRate : current!.PlaybackRate,
    };

    public async ValueTask StopAsync()
    {
        current = null;
        DurationMilliseconds = 0;
        IsPaused = false;
        await engine.StopAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => engine.DisposeAsync();
}
