namespace YokkoNeko.Windows.Audio.Native;

// Called only when an operation has failed. Unknown ABI values stay numeric
// so reports from newer audio libraries still identify the original code.
internal static class NativeAudioReason
{
    internal static string Reason(this NativeAudioResult result) => result switch
    {
        NativeAudioResult.InvalidArgument => "issue.audio.result.argument",
        NativeAudioResult.InvalidState => "issue.audio.result.state",
        NativeAudioResult.NotReady => "issue.audio.result.not_ready",
        NativeAudioResult.OutOfMemory => "issue.audio.result.memory",
        NativeAudioResult.InternalError => "issue.audio.result.internal",
        NativeAudioResult.BackendUnavailable => "issue.audio.result.backend",
        NativeAudioResult.QueueFull => "issue.audio.result.queue",
        _ => $"{(int)result}"
    };

    internal static string Description(this NativeAudioBackendMode backend) => backend switch
    {
        NativeAudioBackendMode.WasapiShared => "audio.shared",
        NativeAudioBackendMode.WasapiExclusive => "audio.exclusive",
        NativeAudioBackendMode.Asio => "ASIO",
        NativeAudioBackendMode.Mobile => "issue.audio.mobile",
        _ => $"{(int)backend}"
    };
}
