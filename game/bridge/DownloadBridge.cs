using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using Godot;
using Godot.Collections;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

public partial class DownloadBridge : Node
{
    [Signal] public delegate void ResultsEventHandler(Array<Dictionary> rows, int next, string problem);
    [Signal] public delegate void ProgressedEventHandler(long received, long total, bool checking);
    [Signal] public delegate void SavedEventHandler(string identity, string title, bool existing, string problem);

    protected ChartDownloads Downloads { get; set; } = null!;
    private ChartOffer[] offers = [];
    private CancellationTokenSource? search, transfer;

    public async void Search(bool bms, string keyword, int offset)
    {
        if (transfer != null) return;
        ClearSearch();
        using var request = new CancellationTokenSource();
        search = request;
        Array<Dictionary> rows = [];
        int next = -1;
        string problem = "";
        try
        {
            var page = await Downloads.SearchAsync(bms ? ChartFormat.Bms : ChartFormat.OsuMania,
                keyword, offset, request.Token);
            if (search != request) return;
            offers = page.Items;
            next = page.Next;
            foreach (var item in offers)
                rows.Add(new()
                {
                    ["title"] = Line(item.Title), ["artist"] = Line(item.Artist), ["credit"] = Line(item.Credit),
                    ["summary"] = item.Detail, ["page"] = item.Page != null, ["bms"] = item.Format == ChartFormat.Bms,
                    ["file"] = item.File?.IdnHost ?? "", ["installed"] = item.Installed,
                    ["pending"] = item.PendingBmsId != null, ["keys"] = item.KeyLabel, ["rating"] = item.RatingLabel,
                    ["maps"] = Maps(item)
                });
        }
        catch (Exception ex) { problem = Problem(ex); }
        if (search != request) return;
        search = null;
        EmitSignal(SignalName.Results, rows, next, problem);
    }

    public void ClearSearch()
    {
        var previous = search;
        search = null;
        previous?.Cancel();
        offers = [];
    }

    public bool OpenSource(int index) =>
        (uint)index < offers.Length && offers[index].Page is { } page &&
        OS.ShellOpen(page.AbsoluteUri) == Error.Ok;

    private static Array<Dictionary> Maps(ChartOffer item)
    {
        Array<Dictionary> maps = [];
        foreach (var (d, index) in item.Difficulties.Select((map, i) => (map, i)).OrderBy(pair => pair.map.Rating))
            maps.Add(new()
            {
                ["index"] = index, ["name"] = Line(d.Name), ["keys"] = d.Keys, ["rating"] = d.Rating,
                ["bpm"] = d.Bpm, ["variable"] = d.VariableBpm, ["seconds"] = d.Seconds
            });
        return maps;
    }

    public async void Install(int index, int difficulty = -1)
    {
        if (transfer != null || search != null || (uint)index >= offers.Length) return;
        using var request = new CancellationTokenSource();
        transfer = request;
        var item = offers[index];
        SavedChart? result = null;
        string problem = "";
        IProgress<TransferProgress> progress = new Progress<TransferProgress>(value =>
        {
            if (transfer == request && !request.IsCancellationRequested)
                EmitSignal(SignalName.Progressed, value.Received, value.Total, value.Checking);
        });
        long last = 0;
        try
        {
            result = await Downloads.InstallAsync(item.SelectDifficulty(difficulty), value =>
            {
                if (!value.Checking && last != 0 && Stopwatch.GetElapsedTime(last).TotalMilliseconds < 100) return;
                last = Stopwatch.GetTimestamp();
                progress.Report(value);
            }, request.Token);
        }
        catch (Exception ex) { problem = request.IsCancellationRequested ? "canceled" : Problem(ex); }
        if (transfer != request) return;
        transfer = null;
        EmitSignal(SignalName.Saved, result?.Identity ?? "", Line(result?.Title ?? ""), result?.Existing ?? false, problem);
    }

    public void CancelTransfer() => transfer?.Cancel();

    private static string Line(string value) =>
        new(value.Take(256).Select(c => char.IsControl(c) ? ' ' : c).ToArray());

    private static string Problem(Exception exception) => exception switch
    {
        DownloadException ex => ex.Message,
        OperationCanceledException => "timeout",
        HttpRequestException => "network",
        UnauthorizedAccessException or IOException => "storage",
        _ => "service"
    };

    public override void _ExitTree()
    {
        ClearSearch();
        var previous = transfer;
        transfer = null;
        previous?.Cancel();
    }
}
