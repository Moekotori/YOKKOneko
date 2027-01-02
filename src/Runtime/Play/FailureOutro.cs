using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Results may be read immediately. A new transport command must first take
// ownership back from this short, interruptible audio tail.
public sealed class FailureOutro
{
    private const int DurationMs = 1260;
    private TaskCompletionSource? skip;
    private Task stop = Task.CompletedTask;

    internal async ValueTask StopAsync(PlaySession session, AudioSession audio, bool animate)
    {
        if (!animate || !audio.TryBrake(DurationMs))
        {
            await session.StopAsync().ConfigureAwait(false);
            return;
        }
        skip = new(TaskCreationOptions.RunContinuationsAsynchronously);
        stop = WindDown(session, skip.Task);
    }

    private static async Task WindDown(PlaySession session, Task interrupted)
    {
        await Task.WhenAny(interrupted, Task.Delay(DurationMs)).ConfigureAwait(false);
        await session.StopAsync().ConfigureAwait(false);
    }

    public void Skip() => skip?.TrySetResult();

    public async ValueTask FinishAsync()
    {
        if (skip == null) return;
        Skip();
        try { await stop.ConfigureAwait(false); }
        finally
        {
            skip = null;
            stop = Task.CompletedTask;
        }
    }
}
