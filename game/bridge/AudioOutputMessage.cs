using System;
using Godot;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Bridge;

internal static class AudioOutputMessage
{
    internal static string Reason(Node owner, ExclusiveOutputIssue issue) => owner.Tr(issue switch
    {
        ExclusiveOutputIssue.InUse => "audio.exclusive_busy",
        ExclusiveOutputIssue.Disabled => "audio.exclusive_disabled",
        ExclusiveOutputIssue.Format => "audio.exclusive_format",
        ExclusiveOutputIssue.LongPeriod => "audio.exclusive_period",
        ExclusiveOutputIssue.Unstable => "audio.exclusive_unstable",
        ExclusiveOutputIssue.Clock => "audio.exclusive_clock",
        _ => "audio.exclusive_unavailable"
    });

    internal static string Error(Node owner, Exception? error) =>
        error is IAudioOutputError { ExclusiveIssue: not ExclusiveOutputIssue.None } failure
            ? string.Format(owner.Tr("audio.exclusive_failed"), Reason(owner, failure.ExclusiveIssue))
            : error?.Message ?? "";
}
