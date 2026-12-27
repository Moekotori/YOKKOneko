namespace YokkoNeko.Runtime.Audio;

/// <summary>
/// PreferredBufferSize is in frames. Zero selects automatic low latency.
/// For either WASAPI mode, PreferredSampleRate = 0 follows the selected endpoint's mix rate.
/// </summary>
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
    int LeadInMilliseconds = 0)
{
    // Explicit opt-in for a shared, automatic WASAPI request. An unavailable
    // or unstable exclusive endpoint may fall back before playback begins.
    public bool PreferExclusive { get; init; }

    // A fixed diagnostic signal prepared by the PCM producer, without a file.
    public bool CalibrationClicks { get; init; }

    // An audio-clock timeline with no backing file. Samples still use the device.
    public int VirtualDurationMs { get; init; }

    public bool CaptureSpectrum { get; init; }

    // A 30 s storyboard intro at half speed. The feeder streams this silence
    // in fixed-size blocks, independent of its length.
    public const int MaxLeadInMilliseconds = 60_000;

    // The transport also covers independent replay speed on top of song speed.
    public const double MinRate = .1;
    public const double MaxRate = 4;
    public static bool SupportsRate(double rate) => rate is >= MinRate and <= MaxRate;
    internal static string RateError => Core.Issue.With("issue.audio.rate", $"{MinRate}", $"{MaxRate}");
}
