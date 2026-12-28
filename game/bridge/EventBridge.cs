using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Mods;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Bridge;

public partial class EventBridge : Node
{
    [Signal] public delegate void DoneEventHandler(string action, Dictionary data, string error);
    private CancellationTokenSource? pending;
    public bool Busy() => pending != null;

    public void ListEvents(OnlineBridge account, string id) =>
        Run(account, new(id == "" ? "list" : "read", Id: id));
    public void Create(OnlineBridge account, string name, string[] charts, int hours, int players, int tries) =>
        Run(account, new("create", Title: name, Charts: charts, Hours: hours, Players: players, Attempts: tries));
    public void StartEntry(OnlineBridge account, SongCatalog catalog, string id, string chart) =>
        Run(account, new("start", Id: id, Chart: chart), catalog);
    public void Locate(OnlineBridge account, SongCatalog catalog, string chart) =>
        Run(account, new("locate", Chart: chart), catalog);
    public void Submit(OnlineBridge account, SongCatalog catalog, string id, string entry, int index, string replay) =>
        Run(account, new("submit", Id: id, Entry: entry, Chart: SongHistory.Identity(catalog.Selected(index))),
            catalog, index, replay);

    private async void Run(OnlineBridge account, EventRequest request, SongCatalog? catalog = null,
        int index = -1, string replay = "")
    {
        if (Busy()) return;
        using var source = pending = new();
        var token = source.Token;
        var charts = catalog?.Charts;
        var connection = account.Client;
        string action = request.Action;
        string error = "";
        Dictionary data = [];
        try
        {
            if (connection == null) throw new OnlineException("expired");
            if (action is "start" or "locate")
            {
                index = await Task.Run(() => SongHistory.Find(charts!, request.Chart, token), token);
                token.ThrowIfCancellationRequested();
                if (index < 0 || charts != catalog!.Charts) throw new OnlineException("missing");
                data["song"] = catalog.ChartDetails(index);
            }
            if (action != "locate")
            {
                var chart = index < 0 ? null : catalog!.Selected(index);
                var store = new ReplayStore(ProjectSettings.GlobalizePath("user://song-select"));
                var page = await Task.Run(async () =>
                {
                    if (action == "submit")
                    {
                        var take = store.Open(replay, request.Chart, chart!.Metadata.Format, chart.Metadata.LaneCount).Replay;
                        if (take.StoppedAtMs != null) throw new OnlineException("failed");
                        var rules = new MatchRules(request.Chart, ManiaModConfigurationCodec.Capture(take.Mods), take.Profile);
                        request = request with { Play = new(rules, take.Inputs.ToArray()) };
                    }
                    return await connection.Events(request, token).ConfigureAwait(false);
                }, token);
                token.ThrowIfCancellationRequested();
                if (action == "start" && charts != catalog!.Charts) throw new OnlineException("missing");
                data["events"] = new Array<Dictionary>(page.List.Select(e => new Dictionary
                {
                    ["id"] = e.Id, ["title"] = e.Title, ["host"] = e.Host, ["ends"] = e.Ends,
                    ["players"] = e.Players, ["tries"] = e.Attempts, ["count"] = e.Count
                }));
                data["songs"] = new Array<Dictionary>(page.Songs.Select(s => new Dictionary
                {
                    ["chart"] = s.Chart, ["title"] = s.Title, ["used"] = s.Used, ["best"] = s.Best
                }));
                data["scores"] = new Array<Dictionary>(page.Scores.Select(r => new Dictionary
                {
                    ["player"] = r.Name, ["points"] = r.Points, ["finished"] = r.Finished
                }));
                data["streak"] = page.Streak;
                data["entry"] = page.Entry;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            error = ex is OnlineException ? ex.Message : "connection";
        }
        finally { if (pending == source) pending = null; }
        if (!token.IsCancellationRequested && IsInsideTree())
            EmitSignal(SignalName.Done, action, data, error);
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }
    public override void _ExitTree() => Cancel();
}
