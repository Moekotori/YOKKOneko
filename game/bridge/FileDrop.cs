using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;

namespace YokkoNeko.Bridge;

public partial class FileDrop : Node
{
    [Signal] public delegate void IdentifiedEventHandler(Godot.Collections.Dictionary files);
    private CancellationTokenSource? pending;
    public bool Inspecting => pending != null;

    public async void Inspect(string[] paths)
    {
        Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        DroppedFiles files;
        try { files = await Task.Run(() => DroppedFiles.Identify(paths, request.Token), request.Token); }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            if (request.IsCancellationRequested) return;
            IssueLog.Warn(e);
            files = new([], [], "", paths.Length);
        }
        if (request.IsCancellationRequested) return;
        pending = null;
        EmitSignal(SignalName.Identified, new Godot.Collections.Dictionary
        {
            ["songs"] = files.Songs, ["skins"] = files.Skins, ["replay"] = files.Replay,
            ["replays"] = files.Replays, ["skipped"] = files.Skipped
        });
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
