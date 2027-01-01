using YokkoNeko.Windows.Audio.Decoding;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

internal sealed class PcmFeeder : IDisposable
{
    private const int decodeBlockFrames = 4096;
    private readonly CancellationTokenSource cancellation = new();
    private readonly TaskCompletionSource primed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Completion { get; }
    internal Task Primed => primed.Task;

    internal PcmSpectrum? Spectrum { get; }

    internal PcmFeeder(DecodedAudioSource source, NativeAudioCore core, int leadFrames, int channels,
        PcmSpectrum? spectrum)
    {
        Spectrum = spectrum;
        // Cancelling start after priming must not cancel ongoing playback.
        var token = cancellation.Token;
        Completion = Task.Run(() => feedPcmAsync(source, core, primed, leadFrames, channels, token));
    }

    internal void Cancel() => cancellation.Cancel();
    public void Dispose() => cancellation.Dispose();

    private async Task feedPcmAsync(
        DecodedAudioSource source,
        NativeAudioCore core,
        TaskCompletionSource primed,
        int leadFrames,
        int channels,
        CancellationToken cancellationToken)
    {
        var samples = new float[decodeBlockFrames * channels];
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
                        sampleCount = frames * channels;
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
                if (accepted != 0)
                    Spectrum?.Push(samples.AsSpan(sampleOffset, (int)accepted * channels));
                sampleOffset += checked((int)accepted * channels);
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
        // Once the output thread has recorded device loss, a concurrent Submit
        // may see a stopped ring. Keep the original fault for the transport.
        catch (NativeAudioException) when (primed.Task.IsCompletedSuccessfully &&
            core.GetStatus() is { State: NativeAudioState.Faulted, BackendErrorStage: > 0 })
        {
        }
        catch (Exception exception)
        {
            primed.TrySetException(exception);
            throw;
        }
    }
}
