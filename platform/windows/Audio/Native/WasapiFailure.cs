namespace YokkoNeko.Windows.Audio.Native;

internal sealed class WasapiOpenException(string message, ExclusiveOutputIssue issue)
    : NativeAudioException(message), IAudioOutputError
{
    public ExclusiveOutputIssue ExclusiveIssue { get; } = issue;
}

internal static class WasapiFailure
{
    // The native check reports its own stages separately from driver HRESULTs.
    internal static ExclusiveOutputIssue Classify(int error, uint stage) => unchecked((uint)error) switch
    {
        0x8889000A => ExclusiveOutputIssue.InUse,       // AUDCLNT_E_DEVICE_IN_USE
        0x8889000E => ExclusiveOutputIssue.Disabled,    // AUDCLNT_E_EXCLUSIVE_MODE_NOT_ALLOWED
        0x88890008 => ExclusiveOutputIssue.Format,      // AUDCLNT_E_UNSUPPORTED_FORMAT
        _ => stage switch
        {
            16 => ExclusiveOutputIssue.LongPeriod,
            18 => ExclusiveOutputIssue.Unstable,
            9 or 10 or 19 => ExclusiveOutputIssue.Clock,
            _ => ExclusiveOutputIssue.Unavailable
        }
    };
}
