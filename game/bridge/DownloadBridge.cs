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
    [Signal] public delegate void ThumbnailReadyEventHandler(int index, Texture2D texture);
    [Signal] public delegate void ContentsReadyEventHandler(int index, Array<Dictionary> songs, string problem, Array<Dictionary> maps);
    [Signal] public delegate void PackArtReadyEventHandler(int index, int part, Texture2D texture);
    [Signal] public delegate void TrackReadyEventHandler(int index, Dictionary row, string problem);
    [Signal] public delegate void ProgressedEventHandler(long received, long total, bool checking, string source);
    [Signal] public delegate void SavedEventHandler(string identity, string title, bool existing, string problem);

    protected ChartDownloads Downloads { get; set; } = null!;
    protected string PreferredMirror { get; set; } = "";
    private ChartOffer[] offers = [];
    // One extra action target for a song opened from the pack, independent of the parent grid.
    private ChartOffer? packSong;
    private readonly DownloadCovers covers = new();
    private CancellationTokenSource? search, transfer, contents;

    public async void Search(string source, string keyword, int offset)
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
            var page = await Downloads.SearchAsync(DownloadQuery.Format(source), keyword, offset, request.Token, source == "OsuPacks");
            if (search != request) return;
            offers = page.Items;
            next = page.Next;
            foreach (var item in offers) rows.Add(Row(item));
        }
        catch (Exception ex) { problem = Problem(ex); }
        if (search != request) return;
        search = null;
        var current = offers;
        EmitSignal(SignalName.Results, rows, next, problem);
        if (current == offers && current.Length != 0)
            await covers.LoadAsync(Downloads, current,
                (index, texture) => EmitSignal(SignalName.ThumbnailReady, index, texture));
    }

    public void ClearSearch(bool discardCovers = false)
    {
        ClearContents();
        covers.Cancel(discardCovers);
        var previous = search;
        search = null;
        previous?.Cancel();
        offers = [];
        packSong = null;
    }

    public async void LoadContents(int index)
    {
        ClearContents();
        if ((uint)index >= offers.Length) return;
        using var request = new CancellationTokenSource();
        contents = request;
        var item = offers[index];
        Array<Dictionary> songs = [];
        string problem = "";
        try
        {
            var detailed = await Downloads.ContentsAsync(item, request.Token);
            if (contents != request) return;
            offers[index] = detailed;
            foreach (var track in detailed.Tracks)
                songs.Add(new() { ["title"] = Line(track.Title), ["artist"] = Line(track.Artist), ["available"] = track.SetId > 0 });
        }
        catch (Exception ex) { problem = Problem(ex); }
        if (contents != request) return;
        EmitSignal(SignalName.ContentsReady, index, songs, problem, Maps(offers[index]));
        if (contents != request) return;
        if (songs.Count != 0)
        {
            var images = offers[index].Tracks.Where(t => t.Thumbnail != null).Take(3)
                .Select(track => (track.Thumbnail, track.Thumbnail)).ToArray();
            await covers.LoadAsync(Downloads, images, (part, texture) =>
                EmitSignal(SignalName.PackArtReady, index, part, texture));
        }
        if (contents == request) contents = null;
    }

    public async void OpenTrack(int index, int position)
    {
        if (transfer != null || (uint)index >= offers.Length) return;
        ClearContents();
        using var request = new CancellationTokenSource();
        contents = request;
        string problem = "";
        packSong = null;
        try
        {
            var track = await Downloads.TrackAsync(offers[index], position, request.Token);
            if (contents != request) return;
            packSong = track;
        }
        catch (Exception ex) { problem = Problem(ex); }
        if (contents != request) return;
        var slot = offers.Length;
        EmitSignal(SignalName.TrackReady, slot, packSong != null ? Row(packSong) : new Dictionary(), problem);
        if (contents != request) return;
        if (packSong != null)
            await covers.LoadAsync(Downloads, new[] { packSong }, (_, texture) =>
                EmitSignal(SignalName.ThumbnailReady, slot, texture));
        if (contents == request) contents = null;
    }

    public void ClearContents()
    {
        if (offers is [{ IsOsuPack: true }, ..]) covers.Cancel();
        var previous = contents;
        contents = null;
        previous?.Cancel();
    }

    private ChartOffer? Target(int index) => index == offers.Length ? packSong :
        (uint)index < offers.Length ? offers[index] : null;

    public bool OpenSource(int index) =>
        Target(index)?.Page is { } page &&
        OS.ShellOpen(page.AbsoluteUri) == Error.Ok;

    private static Dictionary Row(ChartOffer item) => new()
    {
        ["title"] = Line(item.Title), ["artist"] = Line(item.Artist), ["credit"] = Line(item.Credit),
        ["summary"] = Line(item.Detail), ["page"] = item.Page != null,
        ["game"] = item.IsOsuPack ? "OsuPacks" : item.Format.ToString(), ["tag"] = item.PackTag ?? "",
        ["file"] = item.File?.IdnHost ?? "", ["installed"] = item.Installed, ["mirrored"] = item.HasOsuMirrors,
        ["songs"] = item.SongCount, ["oversized"] = item.Oversized,
        ["pending"] = item.PendingBmsId != null, ["keys"] = item.KeyLabel, ["rating"] = item.RatingLabel,
        ["maps"] = Maps(item)
    };

    private static Array<Dictionary> Maps(ChartOffer item)
    {
        Array<Dictionary> maps = [];
        foreach (var (d, index) in item.Difficulties.Select((map, i) => (map, i)).OrderBy(pair => pair.map.Rating))
            maps.Add(new()
            {
                ["index"] = index, ["name"] = Line(d.Caption.Length != 0 ? d.Caption : d.Name),
                ["keys"] = d.Keys, ["rating"] = d.Rating,
                ["bpm"] = d.Bpm, ["variable"] = d.VariableBpm, ["seconds"] = d.Seconds, ["notes"] = d.Notes,
                ["holds"] = d.Holds ?? -1
            });
        return maps;
    }

    public async void Install(int index, int difficulty = -1)
    {
        if (transfer != null || search != null || Target(index) is not { } item) return;
        using var request = new CancellationTokenSource();
        transfer = request;
        SavedChart? result = null;
        string problem = "";
        IProgress<TransferProgress> progress = new Progress<TransferProgress>(value =>
        {
            if (transfer == request && !request.IsCancellationRequested)
                EmitSignal(SignalName.Progressed, value.Received, value.Total, value.Checking, value.Source);
        });
        long last = 0;
        try
        {
            result = await Downloads.InstallAsync(item.SelectDifficulty(difficulty), value =>
            {
                if (value.Received > 0 && value.Received != value.Total && last != 0 &&
                    Stopwatch.GetElapsedTime(last).TotalMilliseconds < 100) return;
                last = Stopwatch.GetTimestamp();
                progress.Report(value);
            }, request.Token, PreferredMirror);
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
        ClearSearch(true);
        var previous = transfer;
        transfer = null;
        previous?.Cancel();
    }
}
