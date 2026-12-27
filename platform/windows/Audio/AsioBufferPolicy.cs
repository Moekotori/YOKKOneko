using YokkoNeko.Core;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

// Called under the playback lifecycle semaphore, never by the audio callback.
// A probe uses a separate silent core so it cannot consume chart PCM, fire a
// pending keysound, advance the song clock or pollute its telemetry.
internal sealed class AsioBufferPolicy
{
    private readonly Dictionary<(string Id, uint Rate), uint> sizes = new();

    internal static bool NeedsMargin(in NativeAudioStatus status) =>
        status.State == NativeAudioState.Faulted ||
        status.CallbackDeadlineMissCount != 0 || status.BackendOverloadCount != 0 ||
        AudioEngineStatus.HasUnstableCadence(status.CallbackCount, status.CallbackCadenceMissCount);

    internal static uint FirstSize(uint rate)
    {
        uint frames = 32;
        while (frames * 1500 < rate && frames < 512)
            frames *= 2;
        return frames;
    }

    internal async ValueTask<uint> ChooseAsync(string? deviceId, uint rate, CancellationToken token)
    {
        var key = (deviceId ?? "", rate);
        if (sizes.TryGetValue(key, out var cached))
            return cached;

        uint first = FirstSize(rate);
        uint chosen = first;
        // Try the two smallest periods. If neither has scheduling headroom,
        // start with four times the initial size and monitor the real stream.
        for (int attempt = 0; attempt < 2 && chosen < first * 4; ++attempt)
        {
            token.ThrowIfCancellationRequested();
            using var probe = new NativeAudioCore(rate, 2, 1, 0);
            probe.FinishPcm();
            probe.Start();
            var output = probe.OpenAsio(deviceId, chosen);
            token.ThrowIfCancellationRequested();
            await Task.Delay(70, token).ConfigureAwait(false);
            var status = probe.GetStatus();
            if (status.State == NativeAudioState.Faulted)
                throw new NativeAudioException(Issue.With("issue.audio.asio_probe",
                    $"{status.BackendErrorStage}", $"{status.BackendError}"));
            if (status.CallbackCount == 0)
            {
                // Some drivers need additional start-up time.
                await Task.Delay(120, token).ConfigureAwait(false);
                status = probe.GetStatus();
                if (status.State != NativeAudioState.Running || status.CallbackCount == 0)
                    throw new NativeAudioException("issue.audio.asio_callback");
            }
            if (!NeedsMargin(status) && (status.CallbackCount >= 20 || output.BufferFrames >= first * 4))
            {
                chosen = output.BufferFrames;
                break;
            }
            // Do not ask for a smaller size if the driver already clamped
            // to a large, fixed buffer. A repeat open would not improve it.
            if (output.BufferFrames >= 2048)
            {
                chosen = output.BufferFrames;
                break;
            }
            chosen = Math.Min(2048u, 2 * Math.Max(chosen, output.BufferFrames));
        }
        if (sizes.Count >= 32)
            sizes.Clear();
        sizes[key] = chosen;
        return chosen;
    }

    internal void Observe(string? deviceId, uint actual, in NativeAudioStatus status)
    {
        var key = (deviceId ?? "", status.SampleRate);
        if (status.State == NativeAudioState.Faulted)
            sizes.Remove(key);
        else if (NeedsMargin(status) && sizes.TryGetValue(key, out uint previous))
            sizes[key] = Math.Max(previous, Math.Min(2048u, actual * 2));
    }
}
