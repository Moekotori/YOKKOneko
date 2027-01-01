using Godot;
using System;
using System.Threading;
using System.Threading.Tasks;
#if GODOT_WINDOWS
using YokkoNeko.Updates;
#endif

namespace YokkoNeko.App;

public partial class WindowsUpdates : Node
{
    [Signal] public delegate void CheckedEventHandler(string version, string notes, long bytes);
    [Signal] public delegate void TransferredEventHandler(long done, long total);
    [Signal] public delegate void PreparedEventHandler();
    [Signal] public delegate void FailedEventHandler(bool paused, string reason);
#if GODOT_WINDOWS
    private WindowsUpdate? session;
    private CancellationTokenSource? pending;
    private bool transferring;

    public string Initialize()
    {
        try
        {
            session = new WindowsUpdate(System.IO.Path.GetDirectoryName(OS.GetExecutablePath())!);
            if (session.Initialize(DisplayServer.GetName() == "headless")) GetTree().Quit();
            return session.Installed;
        }
        catch (Exception e) { Bridge.IssueLog.Warn(e); return ""; }
    }

    public void CheckNow() => Run(false);
    public void DownloadUpdate() => Run(true);
    public void PauseTransfer() { if (transferring) pending?.Cancel(); }

    private async void Run(bool download)
    {
        if (pending != null || session == null) return;
        using var request = new CancellationTokenSource();
        pending = request;
        transferring = download;
        var progress = new Progress<(long Done, long Total)>(p =>
        {
            if (pending == request && !request.IsCancellationRequested)
                EmitSignal(SignalName.Transferred, p.Done, p.Total);
        });
        var active = session;
        try
        {
            if (download)
                await Task.Run(() => active.Download((done, total) =>
                    ((IProgress<(long, long)>)progress).Report((done, total)), request.Token));
            else await Task.Run(() => active.Check(request.Token));
            if (pending != request) return;
            request.Token.ThrowIfCancellationRequested();
            pending = null;
            if (download) EmitSignal(SignalName.Prepared);
            else EmitSignal(SignalName.Checked, active.Target?.Version ?? "", active.Target?.Notes ?? "", active.DownloadBytes);
        }
        catch (Exception e)
        {
            if (pending != request) return;
            pending = null;
            if (!request.IsCancellationRequested) Bridge.IssueLog.Warn(e);
            EmitSignal(SignalName.Failed, request.IsCancellationRequested,
                request.IsCancellationRequested ? "" : Runtime.FailureReason.Describe(e));
        }
    }

    public void RestartUpdated()
    {
        if (session == null || pending != null) return;
        try { session.Install(); GetTree().Quit(); }
        catch (Exception e)
        {
            Bridge.IssueLog.Warn(e);
            EmitSignal(SignalName.Failed, false, Runtime.FailureReason.Describe(e));
        }
    }

    public override void _ExitTree()
    {
        pending?.Cancel();
        pending = null;
        session?.Dispose();
        session = null;
    }
#endif
}
