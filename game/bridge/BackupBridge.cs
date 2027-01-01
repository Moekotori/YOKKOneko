using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library.Backup;

namespace YokkoNeko.Bridge;

public partial class BackupBridge : Node
{
    [Signal] public delegate void FinishedEventHandler(string problem);
    private CancellationTokenSource? pending;

    public async void Start()
    {
        if (pending != null) return;
        string root = ProjectSettings.GlobalizePath("user://");
        using var job = new CancellationTokenSource();
        pending = job;
        var token = job.Token;
        string problem = "";
        try
        {
            await Task.Run(() => PlayerBackup.Create(root, DateOnly.FromDateTime(DateTime.UtcNow), token), token);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            problem = Runtime.FailureReason.Describe(e);
            IssueLog.Warn(problem);
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        finally { if (pending == job) pending = null; }
        if (!token.IsCancellationRequested) EmitSignal(SignalName.Finished, problem);
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
