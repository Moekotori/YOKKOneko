using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;

namespace YokkoNeko.Bridge;

public partial class SuggestionBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Array<Dictionary> rows, string error);
    private CancellationTokenSource? pending;
    private Library.Selection.SongStars? projection;
    private System.Collections.Generic.HashSet<int> previous = [];

    public bool Valid(SongCatalog catalog) => catalog.Stars == projection && !catalog.ActiveMods.HasDynamicRate;

    public async void Read(SongCatalog catalog, int current)
    {
        Cancel();
        if (catalog.ActiveMods.HasDynamicRate)
        {
            EmitSignal(SignalName.Loaded, new Array<Dictionary>(), "goals.dynamic");
            return;
        }
        using var job = pending = new();
        projection = catalog.Stars;
        var source = catalog.Suggestions();
        try
        {
            var skip = previous;
            var results = await Task.Run(() => source.Read(current, job.Token, skip), job.Token);
            if (job != pending) return;
            previous = results.Select(r => r.Index).ToHashSet();
            var rows = new Array<Dictionary>();
            if (Valid(catalog))
                foreach (var item in results)
                {
                    var m = catalog.Selected(item.Index).Metadata;
                    rows.Add(new()
                    {
                        ["index"] = item.Index, ["title"] = SongCatalog.Title(m), ["version"] = m.Difficulty,
                        ["reason"] = item.Reason, ["pattern"] = item.Pattern, ["rate"] = item.Rate,
                        ["accuracy"] = item.Accuracy * 100 ?? -1, ["previous"] = item.PlayedRate ?? 0
                    });
                }
            EmitSignal(SignalName.Loaded, rows, rows.Count == 0 ? "suggest.empty" : "");
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == job)
            {
                IssueLog.Warn(e);
                EmitSignal(SignalName.Loaded, new Array<Dictionary>(), "suggest.empty");
            }
        }
        finally { if (pending == job) pending = null; }
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
