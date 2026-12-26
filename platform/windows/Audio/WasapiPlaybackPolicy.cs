using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

// Owned by the playback lifecycle semaphore. The driver is acquired only after
// the actual song and its samples are ready. Never switch a running clock.
internal sealed class WasapiPlaybackPolicy(TimeProvider? time = null)
{
    private const uint MaximumPeriodUs = 5000;
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private record struct Check(string Device, int Rate, uint Period, ExclusiveOutputIssue Issue, long At);
    private Check? last;

    internal ExclusiveOutputIssue Fallback { get; private set; }

    internal static bool CanProbe(AudioEngineStartRequest request) => request is
        { PreferredBackend: AudioBackendKind.SharedWasapi, PreferExclusive: true, PreferredBufferSize: 0 };

    internal async ValueTask<AudioEngineStartRequest> ResolveAsync(
        AudioEngineStartRequest request, CancellationToken token)
    {
        Fallback = ExclusiveOutputIssue.None;
        if (!OperatingSystem.IsWindows() || request.PreferredBackend is not
                (AudioBackendKind.SharedWasapi or AudioBackendKind.WasapiExclusive))
            return request.PreferExclusive ? request with { PreferExclusive = false } : request;

        bool prefer = CanProbe(request);
        string? device = request.DeviceId;
        bool fixedExclusive = request.PreferredBackend == AudioBackendKind.WasapiExclusive;
        if ((prefer || fixedExclusive) && string.IsNullOrWhiteSpace(device))
        {
            // Keep the same endpoint for the format query, check and playback.
            device = await Task.Run(NativeWasapiDevices.DefaultId, token).ConfigureAwait(false);
            if (fixedExclusive && string.IsNullOrWhiteSpace(device))
                throw new WasapiOpenException("No default WASAPI output.", ExclusiveOutputIssue.Unavailable);
        }
        int rate = request.PreferredSampleRate;
        if (rate == 0)
            rate = await Task.Run(() => NativeWasapiDevices.SharedRate(device), token).ConfigureAwait(false);
        var resolved = request with { DeviceId = device, PreferredSampleRate = rate, PreferExclusive = prefer };
        if (!prefer) return resolved;
        if (string.IsNullOrWhiteSpace(device))
        {
            Fallback = ExclusiveOutputIssue.Unavailable;
            return resolved;
        }
        if (last is { } prior && (prior.Device != device || prior.Rate != rate)) last = null;
        if (last is { Issue: not ExclusiveOutputIssue.None } failure)
        {
            // Avoid reacquiring a failing device on every immediate retry.
            // A transient failure must not blacklist a device for the whole game.
            var cooldown = failure.Issue == ExclusiveOutputIssue.InUse ? 2 : 15;
            if (clock.GetElapsedTime(failure.At).TotalSeconds < cooldown)
            {
                Fallback = failure.Issue;
                return resolved;
            }
            last = null;
        }
        return resolved with { PreferredBackend = AudioBackendKind.WasapiExclusive };
    }

    internal NativeAudioOutputStatus OpenChecked(
        NativeAudioCore core, AudioEngineStartRequest request, CancellationToken token)
    {
        var output = core.OpenWasapi(NativeAudioBackendMode.WasapiExclusive, request.DeviceId,
            0, MaximumPeriodUs, last?.Period ?? 0, token);
        last = new(request.DeviceId!, request.PreferredSampleRate, output.PeriodFrames, ExclusiveOutputIssue.None,
            clock.GetTimestamp());
        return output;
    }

    internal AudioEngineStartRequest Reject(AudioEngineStartRequest request, ExclusiveOutputIssue issue)
    {
        Fallback = issue;
        last = new(request.DeviceId!, request.PreferredSampleRate, 0, issue, clock.GetTimestamp());
        return request with { PreferredBackend = AudioBackendKind.SharedWasapi };
    }

    internal void Observe(in NativeAudioStatus status)
    {
        if (status.State == NativeAudioState.Faulted || status.UnderrunCount != 0 ||
            status.CallbackDeadlineMissCount != 0 || status.BackendOverloadCount != 0 ||
            AudioEngineStatus.HasUnstableCadence(status.CallbackCount, status.CallbackCadenceMissCount))
            last = null;
    }
}
