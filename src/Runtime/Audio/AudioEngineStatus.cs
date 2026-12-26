namespace YokkoNeko.Runtime.Audio;

public readonly record struct AudioEngineStatus(
    AudioBackendKind ActiveBackend,
    string? DeviceName,
    int SampleRate,
    int BufferSize,
    double EstimatedOutputLatencyMilliseconds,
    bool IsExclusive,
    bool IsRunning,
    bool IsFaulted,
    bool HasUnderrun,
    ulong CallbackCount,
    ulong CallbackDeadlineMissCount,
    double CallbackBudgetMilliseconds,
    double MaxCallbackDurationMilliseconds,
    ulong CallbackCadenceMissCount,
    double MaxCallbackIntervalMilliseconds,
    int BackendError,
    uint BackendErrorStage)
{
    public bool HasRepeatedCadenceMisses => HasUnstableCadence(CallbackCount, CallbackCadenceMissCount);

    internal static bool HasUnstableCadence(ulong count, ulong misses) =>
        count >= 20 && misses >= 3 && misses > count / 20;

    public ulong UnderrunCount { get; init; }

    public int SharedTargetFrames { get; init; }

    public bool SharedMarginRestored { get; init; }

    public bool AutomaticAsioBuffer { get; init; }

    public ExclusiveOutputIssue ExclusiveFallbackReason { get; init; }
    public bool WasapiExclusiveFallback => ExclusiveFallbackReason != ExclusiveOutputIssue.None;

    public int DevicePeriodFrames { get; init; }

    public bool UsesWasapiSharedExplicitPeriod { get; init; }

    public int WasapiSharedExplicitPeriodError { get; init; }

    public ulong BackendOverloadCount { get; init; }
}
