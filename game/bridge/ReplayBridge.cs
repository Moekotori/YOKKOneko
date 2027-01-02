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
    [Signal] public delegate void RecordRemovedEventHandler(bool success);

    private CancellationTokenSource? scan, query;
    private ReplayLibrary? library;
    private ReplayShelf? shelf;
    private IndexedChart[] catalogCharts = [];
    public bool Busy => scan != null;

    public async void Refresh(SongCatalog catalog, string[] paths, bool discover, bool defaults, string[] folders)
    {
        Stop(ref scan);
        using var request = scan = new CancellationTokenSource();
        library ??= new(ProjectSettings.GlobalizePath("user://song-select"));
        var charts = catalog.Charts;
        int pendingBefore = shelf == null ? 0 : shelf.Count - shelf.Ready;
        var progress = new Progress<ReplayProgress>(update =>
        {
            if (request != scan) return;
            if (update.Available != null) EmitSignal(SignalName.Available, Receive(update.Available, charts, pendingBefore));
            if (request == scan && update.Total > 0) EmitSignal(SignalName.Progressed, update.Done, update.Total);
        });
        Dictionary report;
        try
        {
            var result = await library.RefreshAsync(charts, catalog.Folders(), paths,
                discover, defaults, progress, request.Token, folders);
            if (scan != request) return;
            report = Receive(result, charts, pendingBefore);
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

    private Dictionary Receive(ReplayImport result, IndexedChart[] charts, int pendingBefore)
    {
        catalogCharts = charts;
        Stop(ref query);
        shelf = result.Shelf;
        var single = result.Single;
        return new()
        {
            ["total"] = shelf.Count, ["ready"] = shelf.Ready, ["added"] = result.Added,
            ["duplicates"] = result.Duplicates, ["skipped"] = result.Skipped, ["limited"] = result.Truncated,
            ["issues"] = result.Errors, ["file"] = single is { Status: ReplayStatus.Ready } ? single.File : "",
            ["unmatched_file"] = single is { Status: not ReplayStatus.Ready },
            ["pending"] = single is { Status: not ReplayStatus.Ready } || shelf.Count - shelf.Ready > pendingBefore
        };
    }

    // The shelf belongs to a specific chart snapshot. Never reuse its indices after a rescan.
    public Dictionary Standings(SongCatalog catalog, int index, bool recent, int first, int count)
    {
        // Imported headers have display labels, not a verified Mod configuration fingerprint.
        if (catalog.FilterScoreMods || !ReferenceEquals(catalog.Charts, catalogCharts) ||
            shelf?.Recordings(index) is not { } recordings)
            return catalog.DisplayScores(index, recent, first, count);

        var chart = catalog.Selected(index);
        int lanes = chart.Metadata.HasScratch ? chart.Metadata.Bms(catalog.AutoScratch).Lanes : 0;
        var page = recordings.Page(catalog.LayoutScores(chart), recent, first, count, lanes,
            catalog.History.RemovedRecordings(chart));
        string? rival = catalog.History.RaceReplay(chart);
        Array<Dictionary> rows = [];
        foreach (var item in page.Rows)
        {
            if (item.Local is { } score)
                rows.Add(catalog.ScoreFields(score, item.Best));
            else if (item.Recording is { } row)
                rows.Add(new()
                {
                    ["record_chart"] = SongHistory.Identity(chart),
                    ["file"] = row.File, ["game"] = row.Game, ["player"] = row.Header.Player, ["name"] = row.Name,
                    ["o2_score"] = row.Header.Summary?.O2JamScore ?? -1,
                    ["score"] = item.Score, ["combo"] = row.Header.Summary?.Combo ?? -1,
                    ["display_grade"] = item.DisplayGrade,
                    ["played"] = row.Played, ["mods"] = row.Header.Mods, ["judgement"] = row.Header.Rules,
                    ["best"] = false, ["failed"] = row.Header.Failed, ["local"] = row.Local, ["rival"] = rival == row.File
                });
        }
        return new() { ["total"] = page.Total, ["rows"] = rows };
    }

    public bool ToggleRival(SongCatalog catalog, int index, string path)
    {
        if (!ReferenceEquals(catalog.Charts, catalogCharts) ||
            shelf?.Recordings(index)?.CanRace(path) != true)
            return false;
        catalog.History.ToggleRaceReplay(catalogCharts[index], path);
        return true;
    }

    public async void RemoveRecord(SongCatalog catalog, int index, Dictionary row)
    {
        bool success = false;
        try
        {
            if ((uint)index >= catalog.Charts.Length) return;
            var chart = catalog.Selected(index);
            string key = SongHistory.Identity(chart);
            if (row["record_chart"].AsString() != key) return;
            if (row.TryGetValue("file", out var file))
            {
                string path = file.AsString();
                if (!ReferenceEquals(catalog.Charts, catalogCharts) || shelf?.Recordings(index)?.Contains(path) != true)
                    return;
                success = await catalog.History.RemoveRecordAsync(chart, null, path);
            }
            else
            {
                int ordinal = row["record_ordinal"].AsInt32();
                var scores = catalog.History.For(key);
                if ((uint)ordinal >= scores.Count) return;
                var score = scores[ordinal];
                if (score.Played != row["played"].AsInt64() || score.Score != row["score"].AsInt32()
                    || (score.ReplayId ?? "") != row["replay"].AsString()) return;
                success = await catalog.History.RemoveRecordAsync(chart, score, null);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { IssueLog.Warn(e); }
        finally
        {
            if (IsInstanceValid(this) && IsInsideTree()) EmitSignal(SignalName.RecordRemoved, success);
        }
    }

    // Only unmatched files need diagnostics in the import dialog.
    public async void ListPending(string search, int first, int count)
    {
        Stop(ref query);
        if (shelf is not { } source) return;
        using var request = query = new CancellationTokenSource();
        try
        {
            var page = await Task.Run(() => source.Page(ReplayFilter.Pending, -1, search, first, count,
                request.Token), request.Token);
            if (query != request) return;
            Array<Dictionary> rows = [];
            foreach (var row in page.Rows)
                rows.Add(new()
                {
                    ["name"] = row.Name, ["game"] = row.Game, ["title"] = row.Title,
                    ["difficulty"] = row.Difficulty, ["status"] = (int)row.Status
                });
            query = null;
            EmitSignal(SignalName.Listed, rows, page.Total);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally { if (query == request) query = null; }
    }

    public void ClosePending() => Stop(ref query);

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
        catalogCharts = [];
    }

    public override void _ExitTree() => Reset();
}
