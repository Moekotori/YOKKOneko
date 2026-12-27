using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// The selection owns this node. Workers never touch the live catalog or Godot controls.
public partial class ReplayBridge : Node
{
    [Signal] public delegate void FinishedEventHandler(Dictionary report);
    [Signal] public delegate void AvailableEventHandler(Dictionary report);
    [Signal] public delegate void ProgressedEventHandler(int done, int total);
    [Signal] public delegate void ListedEventHandler(Array<Dictionary> rows, int total);

    private CancellationTokenSource? scan, query;
    private ReplayLibrary? library;
    private ReplayShelf? shelf;
    private IndexedChart[] catalogCharts = [];
    private SongHistory? history;
    private ReplayRow[] displayed = [];
    public bool Busy => scan != null;
    public int ForChart(int index) => shelf?.ForChart(index) ?? 0;

    public async void Refresh(SongCatalog catalog, string[] paths, bool discover, bool defaults, string[] folders)
    {
        Stop(ref scan);
        using var request = scan = new CancellationTokenSource();
        library ??= new(ProjectSettings.GlobalizePath("user://song-select"));
        var charts = catalog.Charts;
        var progress = new Progress<ReplayProgress>(update =>
        {
            if (request != scan) return;
            if (update.Available != null) EmitSignal(SignalName.Available, Receive(update.Available, charts, catalog.History));
            if (request == scan && update.Total > 0) EmitSignal(SignalName.Progressed, update.Done, update.Total);
        });
        Dictionary report;
        try
        {
            var result = await library.RefreshAsync(charts, catalog.Folders(), paths,
                discover, defaults, progress, request.Token, folders);
            if (scan != request) return;
            report = Receive(result, charts, catalog.History);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            if (scan != request) return;
            report = new() { ["failure"] = Runtime.FailureReason.Describe(ex) };
        }
        scan = null;
        EmitSignal(SignalName.Finished, report);
    }

    private Dictionary Receive(ReplayImport result, IndexedChart[] charts, SongHistory owner)
    {
        history = owner;
        catalogCharts = charts;
        displayed = [];
        Stop(ref query);
        shelf = result.Shelf;
        var single = result.Single;
        return new()
        {
            ["total"] = shelf.Count, ["ready"] = shelf.Ready, ["added"] = result.Added,
            ["duplicates"] = result.Duplicates, ["skipped"] = result.Skipped, ["limited"] = result.Truncated,
            ["issues"] = result.Errors, ["file"] = single is { Status: ReplayStatus.Ready } ? single.File : "",
            ["pending"] = single is { Status: not ReplayStatus.Ready }
        };
    }

    public async void ListPage(int filter, int current, string search, int first, int count)
    {
        Stop(ref query);
        var source = shelf;
        if (source == null)
        {
            EmitSignal(SignalName.Listed, new Array<Dictionary>(), 0);
            return;
        }
        using var request = query = new CancellationTokenSource();
        try
        {
            var page = await Task.Run(() => source.Page((ReplayFilter)filter, current, search, first, count,
                request.Token), request.Token);
            if (query != request) return;
            displayed = page.Rows;
            Array<Dictionary> rows = [];
            foreach (var row in page.Rows)
                rows.Add(new()
                {
                    ["file"] = row.File, ["name"] = row.Name, ["game"] = row.Game,
                    ["title"] = row.Title, ["difficulty"] = row.Difficulty, ["keys"] = row.Keys,
                    ["player"] = row.Header.Player, ["rules"] = row.Header.Rules,
                    ["mods"] = row.Header.Mods, ["events"] = row.Header.Events,
                    ["score"] = row.Header.Summary?.Score ?? -1, ["combo"] = row.Header.Summary?.Combo ?? -1,
                    ["played"] = row.Played, ["local"] = row.Local, ["hash"] = row.Header.ChartKey,
                    ["status"] = (int)row.Status,
                    ["rival"] = row.Status == ReplayStatus.Ready &&
                        history?.RaceReplay(catalogCharts[row.Chart]) == row.File
                });
            query = null;
            EmitSignal(SignalName.Listed, rows, page.Total);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally { if (query == request) query = null; }
    }

    public bool ToggleRival(string path)
    {
        var row = System.Array.Find(displayed, r => r.File == path);
        if (history == null || row is not { Local: false, Status: ReplayStatus.Ready } ||
            (uint)row.Chart >= catalogCharts.Length) return false;
        history.ToggleRaceReplay(catalogCharts[row.Chart], row.File);
        return true;
    }

    private static void Stop(ref CancellationTokenSource? current)
    {
        current?.Cancel();
        current = null;
    }

    public void Cancel()
    {
        Stop(ref scan);
        Stop(ref query);
    }

    public void Reset()
    {
        Cancel();
        shelf = null;
        displayed = [];
        history = null;
        catalogCharts = [];
    }

    public override void _ExitTree() => Reset();
}
