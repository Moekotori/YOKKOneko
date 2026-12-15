namespace YokkoNeko.Runtime.Audio;

/// <summary>PreferredBufferSize is in frames. Zero selects automatic low latency.</summary>
public sealed record AudioEngineStartRequest(
    string AudioPath,
    AudioBackendKind PreferredBackend,
    string? DeviceId,
    int PreferredSampleRate,
    int PreferredBufferSize,
    double StartMilliseconds = 0,
    double PlaybackRate = 1,
    AudioPitchMode PitchMode = AudioPitchMode.Preserve,
    bool DynamicPlaybackRate = false,
    double? FixedFrequencyScale = null,
    int LeadInMilliseconds = 0);
