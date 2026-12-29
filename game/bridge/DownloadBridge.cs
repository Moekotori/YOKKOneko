using System;
using System.Linq;
using System.Threading;
using Godot;
using Godot.Collections;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

public partial class DownloadBridge : Node
{
    [Signal] public delegate void ResultsEventHandler(Array<Dictionary> rows, int next, string problem);
    [Signal] public delegate void ThumbnailReadyEventHandler(int index, Texture2D texture);
    [Signal] public delegate void ContentsReadyEventHandler(int index, Array<Dictionary> songs, string problem,
        Array<Dictionary> maps, bool viaBrowser);
    [Signal] public delegate void PackArtReadyEventHandler(int index, int part, Texture2D texture);
    [Signal] public delegate void TrackReadyEventHandler(int index, Dictionary row, string problem);
    [Signal] public delegate void ProgressedEventHandler(long received, long total, bool checking, string source);
    [Signal] public delegate void TransfersChangedEventHandler(Array<Dictionary> jobs);
    [Signal] public delegate void SavedEventHandler(string key, string identity, string title, bool open);

    protected ChartDownloads Downloads { get; set; } = null!;
    protected string PreferredMirror { get; set; } = "";
    private ChartOffer[] offers = [];
    // One extra action target for a song opened from the pack, independent of the parent grid.
    private ChartOffer? packSong;
    private readonly DownloadCovers covers = new();
    private CancellationTokenSource? search, contents;
    private DownloadQueue? queue;
    private readonly System.Collections.Generic.HashSet<string> savedDuringLookup = [];

    public async void Search(string source, string keyword, int offset)
    {
        ClearSearch();
        using var request = new CancellationTokenSource();
        search = request;
        Array<Dictionary> rows = [];
        int next = -1;
        Uri? coverIndex = null;
        string problem = "";
        try
        {
            var page = await Downloads.SearchAsync(DownloadQuery.Format(source), keyword, offset, request.Token, DownloadQuery.Listing(source));
            if (search != request) return;
            offers = savedDuringLookup.Count == 0 ? page.Items : page.Items.Select(WithSaves)
                .Where(item => !page.HideInstalled || !item.Installed).ToArray();
            next = page.Next;
            coverIndex = page.CoverIndex;
            foreach (var item in offers) rows.Add(Row(item));
        }
        catch (Exception ex) { problem = DownloadException.Code(ex); }
        if (search != request) return;
        search = null;
        var current = offers;
        EmitSignal(SignalName.Results, rows, next, problem);
        if (current == offers && current.Length != 0)
            await covers.LoadAsync(Downloads, current,
                (index, texture) => EmitSignal(SignalName.ThumbnailReady, index, texture), coverIndex);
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
        savedDuringLookup.Clear();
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
            offers[index] = WithSaves(detailed);
            foreach (var track in detailed.Tracks)
                songs.Add(new() { ["title"] = Line(track.Title), ["artist"] = Line(track.Artist), ["available"] = track.SetId > 0 });
        }
        catch (Exception ex) { problem = DownloadException.Code(ex); }
        if (contents != request) return;
        EmitSignal(SignalName.ContentsReady, index, songs, problem, Maps(offers[index]), offers[index].ViaBrowser);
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
        if ((uint)index >= offers.Length) return;
        ClearContents();
        using var request = new CancellationTokenSource();
        contents = request;
        string problem = "";
        packSong = null;
        try
        {
            var track = await Downloads.TrackAsync(offers[index], position, request.Token);
            if (contents != request) return;
            packSong = WithSaves(track);
        }
        catch (Exception ex) { problem = DownloadException.Code(ex); }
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
        ["key"] = item.PackageKey, ["status"] = item.Status,
        ["game"] = item.Game, ["tag"] = item.PackTag ?? "",
        ["file"] = item.File?.IdnHost ?? "", ["installed"] = item.Installed, ["mirrored"] = item.HasOsuMirrors,
        ["songs"] = item.SongCount, ["pack_type"] = item.PackType, ["oversized"] = item.Oversized,
        ["pending"] = item.PendingBmsId != null || item.PendingBmsHash != null ||
            item.BmsEvent != null && item.File == null,
        ["keys"] = item.KeyLabel, ["rating"] = item.RatingLabel,
        ["browser"] = item.ViaBrowser,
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

    public bool Install(int index, int difficulty = -1)
    {
        if (Target(index) is not { } item || difficulty < -1 || difficulty >= item.Difficulties.Length) return false;
        return Enqueue(item.SelectDifficulty(difficulty));
    }

    protected bool Enqueue(ChartOffer item) => EnqueueBatch([item]);

    protected bool EnqueueBatch(ChartOffer[] items)
    {
        if (queue == null)
        {
            queue = new(Downloads);
            queue.Changed += PublishJobs;
            queue.Saved += OnSaved;
            queue.Progressed += OnProgress;
        }
        return queue.EnqueueBatch(items, PreferredMirror);
    }

    public void RetryTransfer(string key) => queue?.Retry(key, PreferredMirror);
    public void RemoveTransfer(string key) => queue?.Remove(key);
    public void ClearTransfers() => queue?.Clear();

    // Resolve only when the queue opens or changes. Transfers never fetch or pin artwork.
    public Dictionary QueueArt()
    {
        Dictionary artwork = [];
        if (queue != null)
            foreach (var job in queue.Jobs)
                if (covers.Cached(job.Item.ThumbnailKey) is { } texture)
                    artwork[job.Key] = texture;
        return artwork;
    }

    private void PublishJobs()
    {
        Array<Dictionary> jobs = [];
        foreach (var job in queue!.Jobs)
            jobs.Add(new()
            {
                ["key"] = job.Key, ["title"] = Line(job.Item.Title), ["problem"] = job.Problem,
                ["canceling"] = jobs.Count == 0 && queue.Canceling,
                ["browser"] = job.Item.ViaBrowser, ["browser_retry"] = queue.BrowserRetry(job),
                ["context"] = job.Item.Difficulties.Length > 0 ? job.Item.Summary : job.Item.PackTag ?? ""
            });
        EmitSignal(SignalName.TransfersChanged, jobs);
    }

    private void OnProgress(TransferProgress value) =>
        EmitSignal(SignalName.Progressed, value.Received, value.Total, value.Checking, value.Source);

    // A search, detail or pack song can have checked the disk just before an install finished.
    private ChartOffer WithSaves(ChartOffer item) =>
        savedDuringLookup.Contains(item.PackageKey) ? item with { Installed = true } : item;

    private void OnSaved(DownloadJob job, SavedChart result)
    {
        if (search != null || contents != null) savedDuringLookup.Add(job.Key);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i].PackageKey == job.Key) offers[i] = offers[i] with { Installed = true };
        if (packSong?.PackageKey == job.Key) packSong = packSong with { Installed = true };
        EmitSignal(SignalName.Saved, job.Key, result.Identity, Line(result.Title), result.Existing && job.Item.Installed);
    }

    private static string Line(string value) =>
        new(value.Take(256).Select(c => char.IsControl(c) ? ' ' : c).ToArray());

    public override void _ExitTree()
    {
        ClearSearch(true);
        if (queue == null) return;
        queue.Changed -= PublishJobs;
        queue.Saved -= OnSaved;
        queue.Progressed -= OnProgress;
        queue.Clear();
        queue = null;
    }
}
