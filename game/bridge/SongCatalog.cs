using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class SongCatalog : Node
{
    [Signal] public delegate void ScannedEventHandler(string message);
    [Signal] public delegate void ListedEventHandler(int count, int selected);
    [Signal] public delegate void CoverLoadedEventHandler(int index, bool full, Texture2D texture);
    [Signal] public delegate void DetailsLoadedEventHandler(int index);
    [Signal] public delegate void LibraryUpdateAvailableEventHandler();
    [Signal] public delegate void StarsLoadedEventHandler();
    [Signal] public delegate void StarProgressEventHandler(int done, int total);
    private IProgress<MountedSongs> updates = null!;
    private CancellationTokenSource? scan, search, details;
    private SongIndex source = new([]);
    private StarCache starCache = null!;
    private CancellationTokenSource? visibleStars;
    private ManiaModSet activeMods = ManiaModSet.Empty;
    internal SongStars Stars { get; private set; } = null!;
    internal StarAlgorithm Algorithm => Stars.Algorithm;
    private SongGroup[] matches = [];
    private SongPack[] packRows = [];
    private SongHistory history = null!;
    private MountedSongs? library;
    private LibraryProgress? progress;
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
    public bool AutoScratch { get; set; }
    internal IndexedChart[] Charts => source.Charts;
    public bool IsReplayFile(string path) => YokkoNeko.Import.Replays.ReplayReader.Supports(path);

    public override void _Ready()
    {
        starCache = new(ProjectSettings.GlobalizePath("user://song-select"));
        Stars = new(source, starCache, StarAlgorithm.Sunny, activeMods, AutoScratch);
        // Capture Godot's main-thread context. Ignore posts from superseded mounts.
        updates = new Progress<MountedSongs>(sender =>
        {
            if (sender == library && scan == null && sender.Changed)
                EmitSignal(SignalName.LibraryUpdateAvailable);
        });
        demos = ProjectSettings.GlobalizePath("res://assets/audio");
        covers.Loaded += (i, full, texture) => EmitSignal(SignalName.CoverLoaded, i, full, texture);
        covers.Missing += i => EmitSignal(SignalName.CoverLoaded, i, true, default(Variant));
    }

    public bool SetStarOptions(int system, ModBridge mods)
    {
        var next = system == 1 ? StarAlgorithm.Neko : StarAlgorithm.Sunny;
        if (Stars.Matches(next, mods.Active, AutoScratch)) return false;
        CancelFilter();
        activeMods = mods.Active;
        Stars = new(source, starCache, next, activeMods, AutoScratch);
        return true;
    }

    public async void RequestStars(int[] ids)
    {
        Cancel(ref visibleStars);
        var ratings = Stars;
        if (ids.Length == 0) return;
        using var request = new CancellationTokenSource();
        visibleStars = request;
        try
        {
            await ratings.ResolveVisibleAsync(ids, () => EmitSignal(SignalName.StarsLoaded), request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) { if (!request.IsCancellationRequested) GD.PushWarning(ex.Message); }
        finally { if (visibleStars == request) visibleStars = null; }
    }

    public void SetDemoFolder(string path) => demos = path;
    public string[] Folders() => roots?.Roots ?? [];
    public string ActiveSource() => roots?.Active ?? LibrarySources.BuiltIn;
    public bool LibraryChanged() => scan == null && library?.Changed == true;
    public bool PrepareLibraryUpdate() => scan == null && library?.PrepareUpdate() == true;
    public bool LibraryChecking() => library?.Validation.IsCompleted == false;
    public bool LibraryPartial() => library?.ShowingBatch == true;
    public bool WatchingSource(string path) => library?.Watching(path) == true;
    public int ScanCount() => progress?.Examined ?? 0;
    public Dictionary LibrarySummary() => new()
    {
        ["songs"] = source.Groups.Length, ["charts"] = source.Charts.Length, ["four"] = source.Four,
        ["seven"] = source.Seven, ["nine"] = source.Nine, ["dp"] = source.Double, ["packs"] = source.Packs.Length
    };
    public int FocusChart() => focus;
    public int FocusGroup() => focus < 0 ? -1 : source.GroupOf(focus).Id;
    public string SaveError() => saveError ?? history?.Error ?? "";
    public void Remember(int index)
    {
        if (roots == null || (uint)index >= source.Charts.Length || focus == index) return;
        bool waitForFocus = focus < 0 && roots.Focus != null && LibraryPartial();
        focus = index;
        if (waitForFocus) return;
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

    public void MountOsu(string[] paths) => BeginScan("@osu", "", null, osu: paths);

    public void ScanDownloads(string identity) =>
        BeginScan(DownloadedCharts.Folder(ProjectSettings.GlobalizePath("user://song-select")), "", identity);

    public void ScanDropped(string[] paths, bool add, int skipped) =>
        BeginScan("@drop", add ? "@add" : "", null, paths, skipped);

    public bool DropAccepted { get; private set; }

    private async void BeginScan(string path, string rootName, string? downloaded, string[]? dropped = null,
        int skipped = 0, string[]? osu = null)
    {
        Cancel(ref scan);
        CancelFilter();
        Cancel(ref details);
        using var request = new CancellationTokenSource();
        scan = request;
        var counter = progress = path == "@update" && progress != null ? progress : new LibraryProgress();
        string message;
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        var mounted = library;
        var current = roots;
        MountedSongs? next = null;
        bool refresh = path == "@update" && mounted != null;
        int accepted = 0;
        bool full = false;
        string? warning = null;
        DropAccepted = false;
        try
        {
            var (result, records, settings) = await Task.Run<(SongSnapshot?, SongHistory, LibrarySources)>(async () =>
            {
                var state = current ?? LibrarySources.Read(directory);
                if (osu != null) state = state.MountOsu(osu, request.Token);
                else if (dropped != null)
                {
                    (next, accepted, full, warning) = await MountedSongs.OpenDropAsync(directory, state, dropped,
                        rootName == "@add", counter, request.Token);
                    if (next != null) state = next.Sources;
                    else if (mounted != null) return (null, history, state);
                }
                else if (!refresh && path is not ("@restore" or "@verify" or "@rebuild"))
                    state = state.Select(rootName == "YOKKO Originals" ? LibrarySources.BuiltIn : path, rootName == "@add");
                if (!string.IsNullOrEmpty(downloaded)) state = state with { Focus = downloaded };
                var mode = path == "@rebuild" ? LibraryOpenMode.Rebuild :
                    path == "@verify" || downloaded != null ? LibraryOpenMode.Verify : LibraryOpenMode.Browse;
                next ??= refresh ? mounted! : await MountedSongs.OpenAsync(directory, state, demos, request.Token,
                    mode, counter);
                return (next.Read(state.Focus, request.Token), history ?? new SongHistory(directory, request.Token), state);
            }, request.Token);
            if (request.IsCancellationRequested) return;
            if (downloaded != null && result?.Songs.Charts.Length == 0)
                throw new System.IO.DirectoryNotFoundException();
            if (result != null)
            {
                if (!refresh)
                {
                    library?.Dispose();
                    next!.UpdateAvailable += updates.Report;
                }
                library = next;
                roots = settings;
                source = result.Songs;
                Stars = new(source, starCache, Algorithm, activeMods, AutoScratch);
                focus = result.Focus;
                history = records;
                if (!refresh && (source.Charts.Length != 0 || settings.Active == LibrarySources.BuiltIn || osu != null))
                {
                    dirty = true;
                    StoreFocus();
                }
            }
            DropAccepted = accepted > 0;
            message = (warning ?? result?.Warning) is { } reason ? Tr("select.incomplete") + "  ·  " + reason :
                source.Charts.Length == 0 || dropped != null && !DropAccepted ? Tr("select.no_supported") : SaveError();
            if (dropped != null && DropAccepted &&
                (dropped.Length + skipped > 1 || !LibraryPartial() && !LibraryChecking()))
            {
                var summary = string.Format(Tr("library.dropped"), accepted, dropped.Length - accepted + skipped);
                message = message.Length == 0 ? summary : summary + "  ·  " + message;
            }
            if (full) message = string.Format(Tr("library.full"), LibrarySources.Limit) +
                (DropAccepted ? "  ·  " + message : "");
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (System.IO.DirectoryNotFoundException) when (downloaded != null) { message = Tr("download.none"); }
        catch (System.IO.DirectoryNotFoundException) when (osu != null) { message = Tr("library.osu.missing"); }
        catch (Exception ex) { message = ex.Message; }
        finally { if (!refresh && next != library) next?.Dispose(); }
        if (request.IsCancellationRequested) return;
        matches = [];
        packRows = [];
        covers.Clear();
        enriched = (-1, null);
        if (!LibraryPartial()) progress = null;
        scan = null;
        EmitSignal(SignalName.Scanned, message);
    }

    public void CancelFilter()
    {
        Cancel(ref search);
        Cancel(ref visibleStars);
    }

    public async void Filter(string text, int keys, int shelf, int order, int selected, int pack = -1, int kind = 0)
    {
        CancelFilter();
        if (source.Groups.Length == 0)
        {
            matches = [];
            EmitSignal(SignalName.Listed, 0, -1);
            return;
        }
        using var request = new CancellationTokenSource();
        search = request;
        var query = new RatedSongQuery(source, Stars);
        bool partial = false;
        void Publish(SongPage page)
        {
            if (request != search || request.IsCancellationRequested) return;
            int target = partial && packRows.Length == 0 ? FocusGroup() : selected;
            matches = page.Groups;
            packRows = page.Packs;
            int position = target < 0 ? -1 : packRows.Length > 0
                ? System.Array.FindIndex(packRows, p => p.Id == target)
                : (uint)target < matches.Length && matches[target].Id == target
                    ? target : System.Array.FindIndex(matches, g => g.Id == target);
            if (partial || page.Total > 0) EmitSignal(SignalName.StarProgress, page.Done, page.Total);
            partial = page.Total > 0;
            if (!partial) search = null;
            EmitSignal(SignalName.Listed, packRows.Length + matches.Length, position);
        }
        try
        {
            var batches = new Progress<SongPage>(Publish);
            var page = await Task.Run(() => query.Run(text, keys, (SongShelf)shelf, (SongOrder)order,
                history, pack, (PackKind)kind, request.Token, batches), request.Token);
            Publish(page);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex) { GD.PushWarning(ex.Message); Publish(new([], [])); }
    }

    internal static string Title(ChartMetadata m) => string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode;
    internal static string Artist(ChartMetadata m) => string.IsNullOrWhiteSpace(m.ArtistUnicode) ? m.Artist : m.ArtistUnicode;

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
                ["four"] = pack.Four, ["seven"] = pack.Seven, ["nine"] = pack.Nine, ["dp"] = pack.Double
            };
        }
        var group = matches[position];
        var m = Selected(group.Charts[0]).Metadata;
        int count = Math.Min(group.Charts.Length, 6);
        int[] widths = new int[count];
        float[] levels = new float[count];
        for (int i = 0; i < count; i++)
        {
            var metadata = Selected(group.Charts[i]).Metadata;
            var rating = Stars.Get(group.Charts[i]);
            widths[i] = rating == null ? metadata.PlayKeys : 0;
            levels[i] = (float)(rating?.Difficulty.Stars ?? 0);
        }
        return new()
        {
            ["id"] = group.Id, ["index"] = group.Charts[0], ["title"] = Title(m), ["artist"] = Artist(m),
            ["count"] = group.Charts.Length, ["liked"] = history.Liked(source, group.Id),
            ["rating_ids"] = group.Charts[..count],
            ["od_keys"] = widths, ["levels"] = levels
        };
    }

    public Array<Dictionary> PackSongs(int position, int limit, int start = 0)
    {
        Array<Dictionary> samples = [];
        var songs = packRows[position].Songs;
        for (int i = Math.Max(start, 0); i < songs.Length && samples.Count < limit; i++)
        {
            var song = songs[i];
            int index = song.Charts[0];
            var m = source.Charts[index].Metadata;
            samples.Add(new()
            {
                ["id"] = song.Id, ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
                ["count"] = song.Charts.Length, ["keys"] = m.Keys ?? 0, ["version"] = m.Difficulty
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
        var identity = SongHistory.Identity(chart);
        var scores = LayoutScores(chart, identity);
        var bms = m.Bms(AutoScratch);
        var rating = Stars.Get(index);
        int holds = (m.HoldCount ?? -1) - (bms.Automatic ? m.ScratchHolds : 0);
        int notes = (m.NoteCount ?? -1) - (bms.Automatic ? m.ScratchCount : 0);
        return new()
        {
            ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
            ["identity"] = identity,
            ["stable_ms"] = RoundPlan.ClampStable((m.Osu?.Stable?.LocalOffsetMs ?? 0) + (m.Osu?.Stable?.OnlineOffsetMs ?? 0)),
            ["end_ms"] = rating?.EndMs ?? m.EndTimeMs ?? m.Osu?.Stable?.TotalTimeMs ?? SongIndex.LengthMs(m),
            ["format"] = chart.FormatName,
            ["auto_scratch"] = bms.Automatic, ["scratch"] = bms.Manual,
            ["layout"] = bms == default ? $"{m.PlayKeys}K" : bms.Label,
            ["lanes"] = bms == default ? m.PlayKeys : bms.Lanes,
            ["has_art"] = chart.Background != null || source.CoverOf(index) != null || chart.Sha256 == null,
            ["version"] = m.Difficulty, ["creator"] = m.Creator, ["keys"] = m.Keys ?? m.PlayKeys,
            ["od"] = m.Osu == null ? -1 : Math.Clamp(m.Osu.OverallDifficulty, 0, 10),
            ["bms_rank"] = m.BmsRank ?? -1, ["source_keys"] = m.Keys ?? 0,
            ["bpm"] = m.CommonBpm ?? m.InitialBpm ?? 0, ["length"] = SongIndex.LengthMs(m) / 1000,
            ["taps"] = notes >= 0 && holds >= 0 ? Math.Max(0, notes - holds) : -1,
            ["holds"] = holds, ["level"] = rating?.Difficulty.Stars ?? 0,
            ["unit"] = rating != null ? "star" : Stars.Pending(index) ? "pending" : "unrated",
            ["star_system"] = rating?.Difficulty.Algorithm.ToString() ?? "",
            ["source_level"] = SongIndex.Level(m), ["source_unit"] = m.Osu?.StarRating is > 0 ? "osu!" : m.Osu != null ? "OD" : "LV",
            ["nps"] = rating?.Difficulty.PeakNps ?? 0, ["jacks"] = rating?.Difficulty.Jacks ?? 0,
            ["chords"] = rating?.Difficulty.Chords ?? 0, ["ln_ratio"] = rating?.Difficulty.Holds ?? 0,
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

    public bool ToggleLike(int position) => history.Toggle(source, matches[position].Id);

    internal void Started(int index) => history.Played(source, source.GroupOf(index).Id);

    private System.Collections.Generic.IReadOnlyList<LocalScore> LayoutScores(IndexedChart chart, string? identity = null)
    {
        var rows = history.For(identity ?? SongHistory.Identity(chart));
        if (!chart.Metadata.HasScratch || rows.Count == 0) return rows;
        var mode = chart.Metadata.Bms(AutoScratch);
        return rows.Where(row => row.Keys == mode.Lanes || mode.Automatic && row.Keys == 0).ToArray();
    }

    public Dictionary Scores(int index, bool recent, int first, int size)
    {
        var rows = LayoutScores(Selected(index));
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
                ["stars"] = row.Difficulty, ["star_system"] = row.StarSystem.ToString(),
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
        CancelFilter();
        Cancel(ref details);
        covers.Clear();
        StoreFocus();
        library?.Dispose();
        library = null;
        saving.GetAwaiter().GetResult();
        history?.FlushAsync().GetAwaiter().GetResult();
        if (history?.Error is { } error) GD.PushWarning(error);
    }
}
