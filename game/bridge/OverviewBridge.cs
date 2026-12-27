using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Owned by the sheet. This also works without a preview track or a live audio device.
public partial class OverviewBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Godot.Collections.Dictionary data);
    private CancellationTokenSource? pending;

    public async void Read(SongCatalog catalog, int id)
    {
        Cancel();
        using var request = pending = new CancellationTokenSource();
        var source = catalog.Stars;
        try
        {
            var view = await Task.Run(() => source.Overview(id, request.Token), request.Token);
            if (pending != request || request.IsCancellationRequested) return;
            if (source != catalog.Stars) { EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary()); return; }
            var h = view.Holds;
            EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary
            {
                ["keys"] = view.Keys, ["columns"] = view.Columns, ["rows"] = view.Rows, ["end"] = view.DurationMs,
                ["cells"] = view.Cells, ["holds"] = h.Count, ["lanes"] = h.Keys,
                ["ratio"] = h.Ratio, ["overlap"] = h.Overlap, ["held"] = h.PeakHeld, ["chord"] = h.PeakRelease,
                ["tails"] = h.ReleasesPerSecond, ["p90"] = h.P90Ms, ["busy"] = h.BusyMs, ["release"] = h.ReleaseMs,
                ["switches"] = h.Alternations, ["alternate"] = h.AlternateMs
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == request && !request.IsCancellationRequested)
            {
                IssueLog.Warn(e);
                EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary());
            }
        }
        finally { if (pending == request) pending = null; }
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }
    public override void _ExitTree() => Cancel();
}
