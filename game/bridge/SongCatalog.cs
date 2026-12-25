using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

public partial class SongCatalog : Node
{
    [Signal] public delegate void ScannedEventHandler(string message);
    [Signal] public delegate void ListedEventHandler(int count, int selected);
    [Signal] public delegate void CoverLoadedEventHandler(int index, bool full, Texture2D texture);
    [Signal] public delegate void DetailsLoadedEventHandler(int index);
    private CancellationTokenSource? scan, search, details;
    private SongIndex source = new([]);
    private SongGroup[] matches = [];
    private SongPack[] packRows = [];
    private SongHistory history = null!;
    private MountedSongs? library;
    private LibrarySources? roots;
    private string demos = "";
    private int focus = -1;
    private bool dirty;
    private Task saving = Task.CompletedTask;
    private volatile string? saveError;
    private readonly SongCovers covers = new();
    private (int Index, IndexedChart? Chart) enriched = (-1, null);
    internal IndexedChart Selected(int index) => enriched.Index == index ? enriched.Chart! : source.Charts[index];
    internal SongHistory History => history;
    internal IndexedChart[] Charts => source.Charts;
    public bool IsReplayFile(string path) => YokkoNeko.Import.Replays.ReplayReader.Supports(path);

    public override void _Ready()
    {
        demos = ProjectSettings.GlobalizePath("res://assets/audio");
        covers.Loaded += (i, full, texture) => EmitSignal(SignalName.CoverLoaded, i, full, texture);
        covers.Missing += i => EmitSignal(SignalName.CoverLoaded, i, true, default(Variant));
    }

    public void SetDemoFolder(string path) => demos = path;
    public string[] Folders() => roots?.Roots ?? [];
    public string ActiveSource() => roots?.Active ?? LibrarySources.BuiltIn;
    public bool LibraryChanged() => scan == null && library?.Changed == true;
    public int FocusChart() => focus;
    public int FocusGroup() => focus < 0 ? -1 : source.GroupOf(focus).Id;
    public string SaveError() => saveError ?? history?.Error ?? "";
    public void Remember(int index)
    {
        if (roots == null || (uint)index >= source.Charts.Length || focus == index) return;
        focus = index;
        roots = roots with { Focus = SongHistory.Identity(source.Charts[index]) };
        dirty = true;
    }

    public void StoreFocus()
    {
        if (!dirty || roots == null) return;
        var path = ProjectSettings.GlobalizePath("user://song-select");
        var state = roots;
        dirty = false;
        saving = saving.ContinueWith(_ =>
        {
            try { state.Save(path); saveError = null; }
            catch (Exception e) { saveError = e.Message; }
        }, TaskScheduler.Default);
    }

    public void RemoveFolder(int index)
    {
        if (roots == null) return;
        roots = roots.Remove(index);
        dirty = true;
        StoreFocus();
    }

    public void Scan(string path, string rootName = "") => BeginScan(path, rootName, null);

    public void ScanDownloads(string identity) =>
        BeginScan(DownloadedCharts.Folder(ProjectSettings.GlobalizePath("user://song-select")), "", identity);

    private async void BeginScan(string path, string rootName, string? downloaded)
    {
        Cancel(ref scan);
        Cancel(ref search);
        Cancel(ref details);
        using var request = new CancellationTokenSource();
        scan = request;
        string message;
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        var mounted = library;
        var current = roots;
        MountedSongs? next = null;
        bool refresh = path == "@update" && mounted != null;
        try
        {
            var (result, records, settings) = await Task.Run(async () =>
            {
                var state = current ?? LibrarySources.Read(directory);
                if (!refresh && path != "@restore")
                    state = state.Select(rootName == "YOKKO Originals" ? LibrarySources.BuiltIn : path, rootName == "@add");
                if (!string.IsNullOrEmpty(downloaded)) state = state with { Focus = downloaded };
                next = refresh ? mounted! : await MountedSongs.OpenAsync(directory, state, demos, request.Token);
                return (next.Read(state.Focus, request.Token), history ?? new SongHistory(directory, request.Token), state);
            }, request.Token);
            if (request.IsCancellationRequested) return;
            if (downloaded != null && result.Songs.Charts.Length == 0)
                throw new System.IO.DirectoryNotFoundException();
            if (!refresh) library?.Dispose();
            library = next;
            roots = settings;
            source = result.Songs;
            focus = result.Focus;
            history = records;
            if (!refresh && (source.Charts.Length != 0 || settings.Active == LibrarySources.BuiltIn))
            {
                dirty = true;
                StoreFocus();
            }
            message = result.Warning is { } reason ? Tr("select.incomplete") + "  ·  " + reason :
                source.Charts.Length == 0 ? Tr("select.no_supported") : SaveError();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (System.IO.DirectoryNotFoundException) when (downloaded != null) { message = Tr("download.none"); }
        catch (Exception ex) { message = ex.Message; }
        finally { if (!refresh && next != library) next?.Dispose(); }
        if (request.IsCancellationRequested) return;
        matches = [];
        packRows = [];
        covers.Clear();
        enriched = (-1, null);
        scan = null;
        EmitSignal(SignalName.Scanned, message);
    }

    public async void Filter(string text, int keys, int shelf, int order, int selected, int pack = -1, int kind = 0)
    {
        Cancel(ref search);
        if (source.Groups.Length == 0)
        {
            matches = [];
            EmitSignal(SignalName.Listed, 0, -1);
            return;
        }
        using var request = new CancellationTokenSource();
        search = request;
        var snapshot = source;
        int position;
        try
        {
            var (groups, packs, current) = await Task.Run(() =>
            {
                var view = (SongShelf)shelf;
                if (view == SongShelf.Packs && pack < 0)
                {
                    var rows = snapshot.QueryPacks(text, keys, (PackKind)kind, request.Token);
                    return (System.Array.Empty<SongGroup>(), rows,
                        selected < 0 ? -1 : System.Array.FindIndex(rows, p => p.Id == selected));
                }
                var list = snapshot.Query(text, keys, view, (SongOrder)order, history, request.Token, pack);
                return (list, System.Array.Empty<SongPack>(),
                    selected < 0 ? -1 : System.Array.FindIndex(list, g => g.Id == selected));
            }, request.Token);
            if (request.IsCancellationRequested) return;
            matches = groups;
            packRows = packs;
            position = current;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex) { GD.PushWarning(ex.Message); matches = []; packRows = []; position = -1; }
        if (request.IsCancellationRequested) return;
        search = null;
        EmitSignal(SignalName.Listed, packRows.Length + matches.Length, position);
    }

    private static string Title(ChartMetadata m) => string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode;
    private static string Artist(ChartMetadata m) => string.IsNullOrWhiteSpace(m.ArtistUnicode) ? m.Artist : m.ArtistUnicode;

    public Dictionary Row(int position)
    {
        if (packRows.Length > 0)
        {
            var pack = packRows[position];
            return new()
            {
                ["id"] = pack.Id, ["index"] = pack.Songs[0].Charts[0], ["title"] = pack.Name,
                ["cover_title"] = Title(source.Charts[pack.Songs[0].Charts[0]].Metadata),
                ["kind"] = (int)pack.Kind, ["songs"] = pack.Songs.Length, ["count"] = 0,
                ["four"] = pack.Four, ["seven"] = pack.Seven
            };
        }
        var group = matches[position];
        var m = Selected(group.Charts[0]).Metadata;
        return new()
        {
            ["id"] = group.Id, ["index"] = group.Charts[0], ["title"] = Title(m), ["artist"] = Artist(m),
            ["count"] = group.Charts.Length, ["liked"] = history.Favourites.Contains(group.Key),
            ["od_keys"] = group.Charts.Take(6).Select(i => Selected(i).Metadata is
                { Osu.StarRating: null or <= 0, Keys: int keys } ? keys : 0).ToArray(),
            ["levels"] = group.Charts.Take(6).Select(i => (float)SongIndex.Level(Selected(i).Metadata)).ToArray()
        };
    }

    public Array<Dictionary> PackSongs(int position, int limit, int start = 0)
    {
        Array<Dictionary> samples = [];
        foreach (var song in packRows[position].Songs.Skip(start).Take(limit))
        {
            int index = song.Charts[0];
            var m = source.Charts[index].Metadata;
            samples.Add(new()
            {
                ["id"] = song.Id, ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
                ["count"] = song.Charts.Length, ["keys"] = m.PlayKeys, ["version"] = m.Difficulty
            });
        }
        return samples;
    }

    public int FindLevel(int position, int index) => packRows.Length > 0 ? 0 :
        System.Array.IndexOf(matches[position].Charts, index);

    public Dictionary Level(int position, int level)
    {
        int index = packRows.Length > 0 ? packRows[position].Songs[0].Charts[0] : matches[position].Charts[level];
        var chart = Selected(index);
        var m = chart.Metadata;
        var scores = history.For(SongHistory.Identity(chart));
        return new()
        {
            ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
            ["identity"] = SongHistory.Identity(chart),
            ["stable_ms"] = (m.Osu?.Stable?.LocalOffsetMs ?? 0) + (m.Osu?.Stable?.OnlineOffsetMs ?? 0),
            ["end_ms"] = m.EndTimeMs ?? m.Osu?.Stable?.TotalTimeMs ?? SongIndex.LengthMs(m),
            ["format"] = chart.FormatName,
            ["auto_scratch"] = m.HasScratch,
            ["has_art"] = chart.Background != null || source.CoverOf(index) != null || chart.Sha256 == null,
            ["version"] = m.Difficulty, ["creator"] = m.Creator, ["keys"] = m.PlayKeys,
            ["od"] = m.Osu == null ? -1 : Math.Clamp(m.Osu.OverallDifficulty, 0, 10),
            ["bms_rank"] = m.BmsRank ?? -1, ["source_keys"] = m.Keys ?? 0,
            ["bpm"] = m.CommonBpm ?? m.InitialBpm ?? 0, ["length"] = SongIndex.LengthMs(m) / 1000,
            ["taps"] = m.NoteCount.HasValue && m.HoldCount.HasValue ? Math.Max(0, m.NoteCount.Value - m.HoldCount.Value) : -1,
            ["holds"] = m.HoldCount ?? -1, ["level"] = SongIndex.Level(m),
            ["unit"] = m.Osu?.StarRating is > 0 ? "star" : m.Osu != null ? "OD" : "LV",
            ["grade"] = scores.MaxBy(x => x.Score)?.Grade ?? ""
        };
    }

    public async void RequestDetails(int index)
    {
        Cancel(ref details);
        var chart = Selected(index);
        if (chart.Sha256 != null || enriched.Index == index) return;
        using var request = new CancellationTokenSource();
        details = request;
        try
        {
            var result = await chart.ReadDetailsAsync(request.Token);
            if (request.IsCancellationRequested) return;
            enriched = (index, result);
            details = null;
            EmitSignal(SignalName.DetailsLoaded, index);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (request.IsCancellationRequested) return;
            details = null;
            GD.PushWarning(ex.Message);
        }
    }

    public void KeepCovers(int[] thumbnails, int active) => covers.Retain(thumbnails, active);

    public Texture2D? Cover(int index, bool full)
    {
        var chart = Selected(index);
        if (chart.Background == null && source.CoverOf(index) is { } fallback)
            chart = chart with { Background = fallback };
        return covers.Get(index, full, chart);
    }

    public bool ToggleLike(int position)
    {
        var key = matches[position].Key;
        history.Toggle(key);
        return history.Favourites.Contains(key);
    }

    internal void Started(int index) => history.Played(source.GroupOf(index).Key);

    public Dictionary Scores(int index, bool recent, int first, int size)
    {
        var rows = history.For(SongHistory.Identity(Selected(index)));
        var newest = rows.Reverse();
        var best = newest.MaxBy(s => s.Score);
        var sorted = recent ? newest : newest.OrderByDescending(s => s.Score);
        Array<Dictionary> displayed = [];
        foreach (var row in sorted.Skip(first).Take(size))
            displayed.Add(new()
            {
                ["grade"] = row.Grade, ["score"] = row.Score, ["accuracy"] = row.Accuracy * 100,
                ["combo"] = row.Combo, ["played"] = row.Played, ["mods"] = row.Mods,
                ["replay"] = row.ReplayId ?? "",
                ["judgement"] = row.JudgementLabel ?? "Neko",
                ["best"] = ReferenceEquals(row, best)
            });
        return new() { ["total"] = rows.Count, ["rows"] = displayed };
    }

    private static void Cancel(ref CancellationTokenSource? request)
    {
        // The previous async handler owns disposal, even when a rescan replaces a filter.
        var previous = request;
        request = null;
        previous?.Cancel();
    }

    public override void _ExitTree()
    {
        Cancel(ref scan);
        Cancel(ref search);
        Cancel(ref details);
        covers.Clear();
        StoreFocus();
        library?.Dispose();
        saving.GetAwaiter().GetResult();
        history?.FlushAsync().GetAwaiter().GetResult();
        if (history?.Error is { } error) GD.PushWarning(error);
    }
}
