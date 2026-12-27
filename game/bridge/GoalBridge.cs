using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// The sheet owns this adapter. Snapshot reads and digest lookups never block input.
public partial class GoalBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Array<Dictionary> rows, string error);
    [Signal] public delegate void LocatedEventHandler(int index, double rate);
    private SongCatalog catalog = null!;
    private TrainingGoals goals = null!;
    private TrainingGoal? draft;
    private CancellationTokenSource? pending;

    public Dictionary Bind(SongCatalog source, int index)
    {
        catalog = source;
        goals = new(source.History);
        if ((uint)index >= source.Charts.Length) return new();
        var active = source.ActiveMods;
        draft = TrainingGoals.Draft(source.Selected(index), source.AutoScratch,
            active.HasDynamicRate ? 1 : active.PlaybackRate);
        return Row(draft);
    }

    private static Dictionary Row(TrainingGoal goal) => new()
    {
        ["id"] = goal.Id, ["chart"] = goal.Chart, ["title"] = goal.Title, ["difficulty"] = goal.Difficulty,
        ["lanes"] = goal.Keys, ["rate"] = goal.Rate, ["accuracy"] = goal.Accuracy * 100,
        ["priority"] = goal.Priority, ["created"] = goal.Created
    };

    public bool Store(string id, double rate, double percent, int priority)
    {
        var target = id.Length == 0 ? draft : goals.Find(id);
        return target != null && goals.Store(target, rate, Math.Round(percent * 100) / 10000, priority);
    }

    public bool Remove(string id) => goals.Remove(id);

    public async void Refresh()
    {
        Cancel();
        using var request = pending = new();
        try
        {
            var history = catalog.History;
            await history.FlushAsync();
            var list = await Task.Run(() => goals.Read(request.Token), request.Token);
            if (pending != request) return;
            var rows = new Array<Dictionary>();
            foreach (var item in list)
            {
                var row = Row(item.Goal);
                row["best"] = item.Best * 100 ?? -1;
                row["achieved"] = item.Achieved ?? -1;
                row["date"] = item.Achieved is >= 0 and <= 253402300799
                    ? DateTimeOffset.FromUnixTimeSeconds(item.Achieved.Value).ToLocalTime().ToString("yyyy-MM-dd") : "";
                row["remaining"] = item.Remaining * 100;
                rows.Add(row);
            }
            EmitSignal(SignalName.Loaded, rows, history.Error ?? "");
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == request)
                EmitSignal(SignalName.Loaded, new Array<Dictionary>(), Runtime.FailureReason.Describe(e));
        }
        finally { if (pending == request) pending = null; }
    }

    public async void Locate(string id)
    {
        if (goals.Find(id) is not { } goal) { EmitSignal(SignalName.Located, -1, 0d); return; }
        Cancel();
        using var request = pending = new();
        var charts = catalog.Charts;
        bool scratch = catalog.AutoScratch;
        try
        {
            int index = await Task.Run(() => TrainingGoals.Locate(charts, scratch, goal, request.Token), request.Token);
            if (pending != request) return;
            if (catalog.Charts != charts || scratch != catalog.AutoScratch) index = -1;
            if (catalog.ActiveMods.HasDynamicRate) index = -2;
            EmitSignal(SignalName.Located, index, goal.Rate);
        }
        catch (OperationCanceledException) { }
        finally { if (pending == request) pending = null; }
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
