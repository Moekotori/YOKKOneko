namespace YokkoNeko.Runtime.Audio;

// Device adapters translate platform codes. The bridge chooses localized text.
public enum ExclusiveOutputIssue
{
    None,
    InUse,
    Disabled,
    Format,
    LongPeriod,
    Unstable,
    Clock,
    Unavailable
}

// The owner can keep the round paused if opening the device fails on resume.
public interface IAudioOutputError
{
    ExclusiveOutputIssue ExclusiveIssue { get; }
}
