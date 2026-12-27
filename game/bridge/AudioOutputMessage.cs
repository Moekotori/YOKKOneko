using System;
using Godot;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Bridge;

internal static class AudioOutputMessage
{
    internal static string Reason(Node owner, ExclusiveOutputIssue issue) => owner.Tr(ReasonKey(issue));

    private static string ReasonKey(ExclusiveOutputIssue issue) => issue switch
    {
        ExclusiveOutputIssue.InUse => "audio.exclusive_busy",
        ExclusiveOutputIssue.Disabled => "audio.exclusive_disabled",
        ExclusiveOutputIssue.Format => "audio.exclusive_format",
        ExclusiveOutputIssue.LongPeriod => "audio.exclusive_period",
        ExclusiveOutputIssue.Unstable => "audio.exclusive_unstable",
        ExclusiveOutputIssue.Clock => "audio.exclusive_clock",
        _ => "audio.exclusive_unavailable"
    };

    internal static string Error(Exception? error)
    {
        if (error == null) return "";
        error = Runtime.FailureReason.Unwrap(error);
        return error is IAudioOutputError { ExclusiveIssue: not ExclusiveOutputIssue.None } failure
            ? Core.Issue.With("audio.exclusive_failed", ReasonKey(failure.ExclusiveIssue))
            : Runtime.FailureReason.Describe(error);
    }
}
