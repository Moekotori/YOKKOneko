using YokkoNeko.Runtime.Audio;

// Deterministic chart timestamps for the local stream test. No audio device.
internal sealed class PreviewAudio : IAudioEngine, ITimestampedAudioClock
{
    public AudioEngineStatus Status => new() { IsRunning = true };
    public double PlaybackTimeMilliseconds { get; private set; }
    public double DurationMilliseconds => 5000;
    public IReadOnlyList<AudioBackendCapabilities> Backends => [];
    public ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(CancellationToken token) =>
        throw new NotSupportedException();
    public ValueTask StartAsync(AudioEngineStartRequest request, CancellationToken token)
    {
        PlaybackTimeMilliseconds = request.StartMilliseconds - request.LeadInMilliseconds;
        return default;
    }
    public bool TryGetPlaybackTimeAtTimestamp(AudioEngineSnapshot snapshot, long stamp, long frequency, out double ms)
    {
        ms = snapshot.PlaybackTimeMilliseconds + stamp * 1000d / frequency;
        return true;
    }
    public ValueTask StopAsync(CancellationToken token) => default;
    public ValueTask DisposeAsync() => default;
}
