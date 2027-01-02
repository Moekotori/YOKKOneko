using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library.Discovery;

namespace YokkoNeko.Bridge;

// Owned by the source picker. Nothing is mounted by discovery alone.
public partial class LibraryLocations : Node
{
    [Signal] public delegate void FoundEventHandler(Array<Dictionary> locations);
    private CancellationTokenSource? pending;

    public async void Find(string[] sources, string custom = "")
    {
        Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        var profile = ProjectSettings.GlobalizePath("user://song-select");
        LocalLibrary[] found;
        Func<string, CancellationToken, System.Collections.Generic.IEnumerable<string>>? database = null;
#if GODOT_WINDOWS
        database = Windows.Library.BmsDatabase.Folders;
#endif
        try { found = await Task.Run(() => LocalLibraries.Find(sources, profile, custom, database, request.Token), request.Token); }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            if (request.IsCancellationRequested) return;
            IssueLog.Warn(e);
            found = [];
        }
        if (request.IsCancellationRequested) return;
        pending = null;
        Array<Dictionary> rows = [];
        foreach (var location in found)
            rows.Add(new()
            {
                ["name"] = location.Name,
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
