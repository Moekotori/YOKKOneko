using System;
using Godot;
using YokkoNeko.Runtime;

namespace YokkoNeko.Bridge;

/// <summary>Godot-side warnings use the same formatter as the visible notice.</summary>
internal static class IssueLog
{
    internal static void Warn(Exception error) => Warn(FailureReason.Describe(error));

    internal static void Warn(string reason)
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
        {
            Callable.From(() => Warn(reason)).CallDeferred();
            return;
        }
        var formatter = GD.Load<GDScript>("res://components/issue_text.gd");
        GD.PushWarning(formatter.Call("render", reason).AsString());
    }
}
