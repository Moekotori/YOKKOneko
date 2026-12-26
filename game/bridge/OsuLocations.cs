using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library;

namespace YokkoNeko.Bridge;

// Owned by the source picker. Nothing is mounted by discovery alone.
public partial class OsuLocations : Node
{
    [Signal] public delegate void FoundEventHandler(Array<Dictionary> locations);
    private CancellationTokenSource? pending;

    public async void Find(string[] sources)
    {
        Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        OsuLibraryLocation[] found;
        try { found = await Task.Run(() => OsuLibraryLocations.Find(sources, request.Token), request.Token); }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            if (request.IsCancellationRequested) return;
            GD.PushWarning(e.Message);
            found = [];
        }
        if (request.IsCancellationRequested) return;
        pending = null;
        Array<Dictionary> rows = [];
        foreach (var location in found)
            rows.Add(new()
            {
                ["name"] = location.Client == OsuClient.Lazer ? "osu!lazer" : "osu!stable",
                ["path"] = location.Path, ["target"] = location.Target, ["index"] = location.SourceIndex
            });
        EmitSignal(SignalName.Found, rows);
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
