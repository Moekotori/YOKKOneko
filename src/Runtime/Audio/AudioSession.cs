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
    private AudioEngineStartRequest? current;
    internal bool HasTrack => current != null;
    private volatile Skins.MenuSoundBank? activeMenu;
    public Skins.MenuSoundBank? Menu { get; set; }
    public bool Click(int kind) => activeMenu is { } menu && menu == Menu && menu.Trigger(kind);

    // Menu and chart playback share one native prepared set. Swap only while stopped.
    public async ValueTask ClearMenuAsync(CancellationToken token)
    {
        if (activeMenu == null || Samples == null) return;
        activeMenu = null;
        await Samples.PrepareSamplesAsync([], token).ConfigureAwait(false);
    }

    public async ValueTask PlayMenuAsync(AudioEngineStartRequest request, CancellationToken token)
    {
        var menu = Menu;
        if (activeMenu != menu && Samples is { } output)
        {
            await ClearMenuAsync(token).ConfigureAwait(false);
            if (menu != null)
            {
                await menu.BindAsync(output, token).ConfigureAwait(false);
                activeMenu = menu;
            }
        }
        if (request.AudioPath.Length != 0 || menu?.HasSounds == true)
            await PlayAsync(request, token).ConfigureAwait(false);
    }
    public bool IsPaused { get; private set; }
    public double DurationMilliseconds { get; private set; }
    public double TimeAt(AudioEngineSnapshot snapshot, long timestamp, long frequency) =>
        engine is ITimestampedAudioClock clock &&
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
            throw new ArgumentOutOfRangeException(nameof(milliseconds));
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
            throw new InvalidOperationException("Start playback before changing the active output.");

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
                throw new AggregateException("Output change and recovery both failed.", error, rollback);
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
