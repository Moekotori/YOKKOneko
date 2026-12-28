namespace YokkoNeko.Runtime.Audio;

// Hand the shared engine back only after all pending loads and the last stop have completed.
// All public commands come from the owner thread. No worker continuation needs that thread.
public sealed class PreviewSession(AudioSession audio)
{
    private CancellationTokenSource? request;
    private Task pending = Task.CompletedTask;
    private IDisposable? lease;
    public Task Pending => pending;
    public bool Busy => !pending.IsCompleted;
    public bool HasTrack => !Busy && lease != null;
    public Exception? Failure => pending.Exception is { } error ? FailureReason.Unwrap(error) : null;
    public string? Error => Failure is { } error ? FailureReason.Describe(error) : null;
    public bool Paused => !Busy && audio.IsPaused;
    public double Duration => Busy ? 0 : audio.DurationMilliseconds;
    public double Position => Busy ? 0 : audio.Snapshot.PlaybackTimeMilliseconds;

    public void Start(Func<CancellationToken, (AudioEngineStartRequest Track, IDisposable Lease)> open)
    {
        Replace(async token =>
        {
            // Keep the current decoder fed while extracting an archive or rendering a mix.
            // A superseded open can hand the still-playing track on to the next request.
            (AudioEngineStartRequest Track, IDisposable Lease) next;
            try
            {
                next = open(token);
            }
            catch when (!token.IsCancellationRequested)
            {
                await Release().ConfigureAwait(false);
                throw;
            }
            try
            {
                token.ThrowIfCancellationRequested();
                await Release().ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                next.Lease.Dispose();
                throw;
            }
            lease = next.Lease;
            try
            {
                if (next.Track.AudioPath.Length != 0 || next.Track.VirtualDurationMs > 0)
                    await audio.PlayAsync(next.Track with { CaptureSpectrum = true }, token).ConfigureAwait(false);
            }
            catch
            {
                await Release().ConfigureAwait(false);
                throw;
            }
        });
    }

    public void Seek(double fraction)
    {
        if (!Busy && lease != null)
        {
            var position = Math.Clamp(fraction, 0, 1) * Duration;
            Replace(token => audio.SeekAsync(position, token).AsTask());
        }
    }

    public void Toggle()
    {
        if (!Busy && lease != null)
            Replace(token => audio.IsPaused ? audio.ResumeAsync(token).AsTask() : audio.PauseAsync().AsTask());
    }

    public Task StopAsync()
    {
        Replace(_ => Release(), stopping: true);
        return pending;
    }

    private async Task Release()
    {
        if (lease == null) return;
        await audio.StopAsync().ConfigureAwait(false);
        var last = lease;
        lease = null;
        last.Dispose();
    }

    private void Replace(Func<CancellationToken, Task> action, bool stopping = false)
    {
        var superseded = request;
        superseded?.Cancel();
        request = stopping ? null : new();
        var token = request?.Token ?? CancellationToken.None;
        var previous = pending;
        pending = Task.Run(async () =>
        {
            try { await previous.ConfigureAwait(false); }
            catch (Exception) { /* A newer selection supersedes the previous failure. */ }
            finally { superseded?.Dispose(); }
            token.ThrowIfCancellationRequested();
            await action(token).ConfigureAwait(false);
        });
    }
}
