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
    internal ArchivePasswordScope.Prompt? AskPassword { get; set; }
    private IProgress<MountedSongs> updates = null!;
    private CancellationTokenSource? scan, search;
    private SongIndex source = new([]);
    private StarCache starCache = null!;
    private CancellationTokenSource? visibleStars;
    private SongRatingSelection ratings = null!;
    internal ManiaModSet ActiveMods => ratings.ActiveMods;
    internal PressureCalculator? Pressure { get; private set; }
    internal IDanEstimator? DanEstimator { get; private set; }
    internal SongStars Stars => ratings.Visible;
    internal StarAlgorithm Algorithm => Stars.Algorithm;
    public string WithPattern(string query, string label) => RatedSongQuery.WithPattern(query, label);
    public double[] ReadSkillRanges(string query) => SkillRanges.Read(query);
    public int InvalidSkillRange(double[] values) => SkillRanges.InvalidRange(values);
    public string WithSkillRanges(string query, double[] values, bool clear) => SkillRanges.Edit(query, values, clear);
    private System.Collections.Generic.IReadOnlyDictionary<int, double>? matchedRates;
    private SongGroup[] matches = [];
    private SongPack[] packRows = [];
    private SongPack[]? groupSource;
    private SongPack[] listedPacks = [];

    private SongHistory history = null!;
    private MountedSongs? library;
    private LibraryProgress? progress;
    private LibrarySources? roots;
    private string demos = "";
    private int focus = -1;
    private bool dirty;
    private Task saving = Task.CompletedTask;
    private volatile string? saveError;
    private readonly SongCovers covers;
    private CachedSelection? standby;
    private bool parked;
    private readonly RecentChartDetails enriched = new();
    internal IndexedChart Selected(int index) => enriched.Get(index) ?? source.Charts[index];
    internal SongHistory History => history;
    public bool AutoScratch { get; set; }
    internal IndexedChart[] Charts => source.Charts;
    internal Library.Dans.DanDirectoryCache Courses => source.Courses;
    internal SongSuggestions Suggestions() => new(source.Charts, matches, Stars, history.All.ToArray());
    internal SongRotation Rotation() => new(source.Charts, matches, Stars, history.All.ToArray(), AutoScratch);
    public bool IsReplayFile(string path) => YokkoNeko.Import.Replays.ReplayReader.Supports(path);

    public SongCatalog() => covers = new(enriched);

    public override void _Ready()
    {
        starCache = new(ProjectSettings.GlobalizePath("user://song-select"), persistMinaPatterns: true);
        ratings = new(new SongStars(source, starCache, StarAlgorithm.Osu, ManiaModSet.Empty, AutoScratch));
        // Capture Godot's main-thread context. Ignore posts from superseded mounts.
        updates = new Progress<MountedSongs>(sender =>
        {
            if (!parked && sender == library && scan == null && sender.Changed)
                EmitSignal(SignalName.LibraryUpdateAvailable);
        });
        demos = ProjectSettings.GlobalizePath("res://assets/audio");
        covers.Loaded += (i, full, texture) => EmitSignal(SignalName.CoverLoaded, i, full, texture);
        covers.Missing += (i, full) => EmitSignal(SignalName.CoverLoaded, i, full, default(Variant));
    }

    // Return whether to re-filter. The Mods applied signal already refreshes visible cards.
    public bool SetStarOptions(int system, ModBridge mods, SongPreview preview)
    {
        Pressure = preview.Pressure;
        DanEstimator = preview.DanEstimator;
        var next = ChartDifficulty.Select((StarAlgorithm)system);
        if (Stars.Matches(next, mods.Active, AutoScratch) && Stars.Calculator == preview.PatternCalculator) return false;
        Cancel(ref visibleStars);
        if (!ratings.Update(next, mods.Active, AutoScratch, preview.PatternCalculator)) return false;
        Cancel(ref search);
        return true;
    }

    public async void RequestStars(int[] ids, int patternCount = 0)
    {
        bool replacing = visibleStars != null;
        Cancel(ref visibleStars);
        var visible = Stars;
        if (ids.Length == 0) return;
        using var request = new CancellationTokenSource();
        visibleStars = request;
        try
        {
            await visible.ResolveVisibleAsync(ids, () => EmitSignal(SignalName.StarsLoaded), request.Token, replacing, patternCount);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) { if (!request.IsCancellationRequested) IssueLog.Warn(ex); }
        finally { if (visibleStars == request) visibleStars = null; }
    }

    public void SetDemoFolder(string path) => demos = path;

    internal CachedSelection Prepare()
    {
        ReleaseCache();
        return standby = new();
    }

    public void ReleaseCache()
    {
        standby?.Dispose();
        standby = null;
        if (!parked) return;
        parked = false;
        CloseLibrary();
        focus = -1;
        progress = null;
        _ = starCache.ReleaseAsync();
        ReplaceSource(new([]));
    }

    private void ReplaceSource(SongIndex next)
    {
        source = next;
        ratings = new(new SongStars(source, starCache, Algorithm, ActiveMods, AutoScratch, Stars.Calculator));
    }

    public void Park()
    {
        parked = true;
        CancelFilter();
        ratings.ClearFilter();
        covers.Clear();
        matches = [];
        matchedRates = null;
        groupSource = null;
        listedPacks = packRows = [];
        enriched.Clear();
        // Keep only a usable view. An import or partial scan cannot publish into a hidden page.
        if (scan != null || library == null || LibraryPartial() || roots?.IsDefaultView() != true ||
            source.Charts.Length is 0 or > CachedSelection.ChartLimit)
            ReleaseCache();
    }

    public string[] Folders() => roots?.Roots ?? [];
    internal MountedSongs? Mounted => library;
    public string ActiveSource() => roots?.Active ?? LibrarySources.BuiltIn;
    public bool LibraryChanged() => scan == null && library?.Changed == true;
    public bool PrepareLibraryUpdate() => scan == null && library?.PrepareUpdate() == true;
    public bool LibraryChecking() => library?.Validation.IsCompleted == false;
    public bool LibraryPartial() => library?.ShowingBatch == true;
    public bool WatchingSource(string path) => library?.Watching(path) == true;
    public int ScanCount() => progress?.Examined ?? 0;
    public Dictionary LibrarySummary() => new()
    {
        ["songs"] = source.Groups.Length, ["charts"] = source.Charts.Length, ["four"] = source.Four, ["five"] = source.Five,
        ["six"] = source.Six, ["seven"] = source.Seven, ["eight"] = source.Eight, ["nine"] = source.Nine,
        ["ten"] = source.Ten, ["dp"] = source.Double, ["packs"] = source.Packs.Length
    };
    public int FocusChart() => focus;
    public int GroupFor(int index) => (uint)index < source.Charts.Length ? source.GroupOf(index).Id : -1;
    public int FocusGroup() => focus < 0 ? -1 : source.GroupOf(focus).Id;
    public string SaveError() => saveError ?? history?.Error ?? "";
    public void Remember(int index)
    {
        if (roots == null || (uint)index >= source.Charts.Length || focus == index) return;
        library?.Navigated();
        starCache.Navigated();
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
            catch (Exception e) { saveError = Runtime.FailureReason.Describe(e); }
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

    public void MountOsu(string[] paths) => BeginScan("@osu", "", null, mounts: paths);
    public void MountLibraries(string[] paths) => BeginScan("@libraries", "", null, mounts: paths);

    public void ScanDownloads(string identity) =>
        BeginScan(DownloadedCharts.Folder(ProjectSettings.GlobalizePath("user://song-select")), "", identity);

    // DownloadImport already verified and indexed the archive. Keep mounted
    // courses available while background validation checks the other roots.
    public void ScanDanDownloads(string identity) =>
        BeginScan(DownloadedCharts.Folder(ProjectSettings.GlobalizePath("user://song-select")), "@add", identity);

    public void ScanDanFiles(string[] paths)
    {
        if (paths.Length == 0) BeginScan("@courses-rescan", "@add", null);
        else BeginScan("@courses", "@add", null, paths);
    }

    public void ScanDropped(string[] paths, bool add, int skipped) =>
        BeginScan("@drop", add ? "@add" : "", null, paths, skipped);

    public bool DropAccepted { get; private set; }

    private async void BeginScan(string path, string rootName, string? downloaded, string[]? dropped = null,
        int skipped = 0, string[]? mounts = null)
    {
        if (path != "@restore") ReleaseCache();
        Cancel(ref scan);
        CancelFilter();
        enriched.Clear();
        using var request = new CancellationTokenSource();
        scan = request;
        if (parked)
        {
            parked = false;
            // Reuse the mounted view and its ongoing validation. Deliver after the caller binds its signals.
            await Task.Yield();
            if (request.IsCancellationRequested) return;
            scan = null;
            EmitSignal(SignalName.Scanned, SaveError());
            return;
        }
        var counter = progress = path == "@update" && progress != null ? progress : new LibraryProgress();
        string message;
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        var mounted = library;
        var current = roots;
        using var cached = Interlocked.Exchange(ref standby, null);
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
                using var access = new ArchivePasswordScope(AskPassword);
                var state = current ?? LibrarySources.Read(directory);
                if (mounts != null) state = path == "@osu" ? state.MountOsu(mounts, request.Token)
                    : state.MountLibraries(mounts, request.Token);
                else if (dropped != null)
                {
                    dropped = DroppedFiles.GroupVolumes(dropped);
                    (next, accepted, full, warning) = await MountedSongs.OpenDropAsync(directory, state, dropped,
                        rootName == "@add", counter, request.Token, courseImport: path == "@courses");
                    if (next != null) state = next.Sources;
                    else if (mounted != null) return (null, history, state);
                }
                else if (path == "@restore") state = state.DefaultView();
                else if (path == "@courses-rescan") state = state.Select(LibrarySources.All);
                else if (!refresh && path is not ("@verify" or "@rebuild"))
                    state = state.Select(rootName == "YOKKO Originals" ? LibrarySources.BuiltIn : path, rootName == "@add");
                if (!string.IsNullOrEmpty(downloaded)) state = state.WithImportedChart(downloaded);
                var mode = path == "@rebuild" ? LibraryOpenMode.Rebuild :
                    path is "@verify" or "@courses-rescan" || downloaded != null && state.Active != LibrarySources.All
                        ? LibraryOpenMode.Verify : LibraryOpenMode.Browse;
                next ??= refresh ? mounted! : await MountedSongs.OpenAsync(directory, state, demos, request.Token,
                    mode, counter, cached);
                var delay = path == "@restore" ? TimeSpan.FromSeconds(1) : TimeSpan.Zero;
                var snapshot = next.Read(state.Focus, request.Token, delay);
                // A large home index can still be in the young generations. Let the
                // desktop collector reclaim temporary lookup tables before first input.
                if (cached != null && path == "@restore" && !next.ShowingBatch &&
                    OperatingSystem.IsWindows() && snapshot.Songs.Charts.Length >= 10000 &&
                    System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.Interactive &&
                    GC.GetGCMemoryInfo().GenerationInfo[1].SizeAfterBytes >= 16L * 1024 * 1024)
                    GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
                return (snapshot, history ?? new SongHistory(directory, request.Token), state);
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
                ReplaceSource(result.Songs);
                focus = result.Focus;
                history = records;
                if (!refresh && (source.Charts.Length != 0 || settings.Active == LibrarySources.BuiltIn || mounts != null))
                {
                    dirty = true;
                    StoreFocus();
                }
            }
            DropAccepted = accepted > 0 || path == "@courses-rescan" && source.Charts.Length != 0;
            message = (warning ?? result?.Warning) is { } reason ? Core.Issue.With("issue.join", "select.incomplete", reason) :
                source.Charts.Length == 0 || dropped != null && !DropAccepted ? "select.no_supported" : SaveError();
            if (dropped != null && DropAccepted && (path != "@courses" || accepted < dropped.Length) &&
                (dropped.Length + skipped > 1 || !LibraryPartial() && !LibraryChecking()))
            {
                var summary = Core.Issue.With("library.dropped", $"{accepted}", $"{dropped.Length - accepted + skipped}");
                message = message.Length == 0 ? summary : Core.Issue.With("issue.join", summary, message);
            }
            if (full)
            {
                var limit = Core.Issue.With("library.full", $"{LibrarySources.Limit}");
                message = DropAccepted && message.Length != 0 ? Core.Issue.With("issue.join", limit, message) : limit;
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (System.IO.DirectoryNotFoundException) when (downloaded != null) { message = "download.none"; }
        catch (System.IO.DirectoryNotFoundException) when (path == "@osu") { message = "library.osu.missing"; }
        catch (Exception ex) { message = Runtime.FailureReason.Describe(ex); }
        finally { if (!refresh && next != library) next?.Dispose(); }
        if (request.IsCancellationRequested) return;
        matches = [];
        matchedRates = null;
        packRows = [];
        covers.Clear();
        if (!LibraryPartial()) progress = null;
        scan = null;
        EmitSignal(SignalName.Scanned, message);
    }

    public void CancelFilter()
    {
        Cancel(ref search);
        Cancel(ref visibleStars);
    }

    public async void Filter(string text, int keys, int shelf, int order, int selected, int pack = -1, int kind = 0,
        int chart = -1, bool preferBest = false)
    {
        CancelFilter();
        if (source.Groups.Length == 0)
        {
            matches = [];
            matchedRates = null;
            listedPacks = packRows = [];
            groupSource = null;
            EmitSignal(SignalName.Listed, 0, -1);
            return;
        }
        using var request = new CancellationTokenSource();
        search = request;
        var query = new RatedSongQuery(source, ratings.ForFilter(text, keys, shelf, order, pack, kind));
        var scope = pack < 0 ? null : groupSource?.FirstOrDefault(p => p.Id == pack)?.Songs;
        bool partial = false;
        void Publish(SongPage page)
        {
            if (request != search || request.IsCancellationRequested) return;
            int target = partial && packRows.Length == 0 ? FocusGroup() : selected;
            matchedRates = page.MatchedRates;
            if (pack < 0)
            {
                groupSource = page.Source;
                listedPacks = page.Packs;
            }
            matches = page.Groups;
            packRows = page.Packs;
            int position = target < 0 ? -1 : packRows.Length > 0
                ? System.Array.FindIndex(packRows, p => p.Id == target)
                : (uint)target < matches.Length && matches[target].Id == target
                    ? target : System.Array.FindIndex(matches, g => g.Id == target);
            int focus = partial ? FocusChart() : chart;
            if (page.Standalone && focus >= 0 && System.Array.FindIndex(matches, g => g.Charts[0] == focus) is >= 0 and var exact)
                position = exact;
            if (preferBest && !partial && page.BestMatchCount > 0 && position >= page.BestMatchCount)
                position = -1;
            if (partial || page.Total > 0) EmitSignal(SignalName.StarProgress, page.Done, page.Total);
            partial = page.Total > 0;
            if (!partial) search = null;
            EmitSignal(SignalName.Listed, packRows.Length + matches.Length, position);
        }
        try
        {
            var batches = new Progress<SongPage>(Publish);
            var page = await Task.Run(() => query.Run(text, keys, (SongShelf)shelf, (SongOrder)order,
                history, pack, (PackKind)kind, request.Token, batches, scope), request.Token);
            Publish(page);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex) { IssueLog.Warn(ex); Publish(new([], [])); }
    }

    internal static string Title(ChartMetadata m) => string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode;
    internal static string RatingUnit(StarAlgorithm algorithm, double value) =>
        algorithm == StarAlgorithm.Etterna ? value > 0 ? "msd" : "unrated" : "star";
    internal static string Artist(ChartMetadata m) => string.IsNullOrWhiteSpace(m.ArtistUnicode) ? m.Artist : m.ArtistUnicode;

    public Dictionary LocalCollections(int index)
    {
        Dictionary result = new();
        foreach (var name in history.CollectionNames) result[name] = history.Contains(name, Selected(index));
        return result;
    }

    public Dictionary PracticeRanges(int index)
    {
        var result = new Dictionary();
        foreach (var range in history.PracticeFor(SongHistory.Identity(Selected(index))))
            result[new Vector2I(range.From, range.To)] = range.Name;
        return result;
    }

    public bool EditPractice(int index, Vector2I span, string name, bool remove) =>
        history.EditPractice(SongHistory.Identity(Selected(index)), new(span.X, span.Y, name), remove);

    public bool EditCollection(int index, string name, string next) => history.EditCollection(name, next, Selected(index));

    public void SetSvOverride(int index, int state)
    {
        if ((uint)index >= source.Charts.Length || state is < -1 or > 1) return;
        history.SetSvOverride(source.Charts[index], state < 0 ? null : state == 1);
    }

    public int Recommend(int row, int keys, double target) =>
        packRows.Length == 0 ? Stars.Recommend(matches[row], keys, target) : 0;

    public Vector2I LocateChart(int index)
    {
        if ((uint)index >= source.Charts.Length) return new(-1, -1);
        int group = source.GroupOf(index).Id;
        for (int row = 0; row < matches.Length; row++)
        {
            if (matches[row].Id != group) continue;
            int level = System.Array.IndexOf(matches[row].Charts, index);
            if (level >= 0) return new(row, level);
        }
        return new(-1, -1);
    }

    public Dictionary AdjacentPack(int id, int step)
    {
        int at = System.Array.FindIndex(listedPacks, p => p.Id == id);
        return at < 0 || listedPacks.Length < 2 ? new() : PackRow(listedPacks[(at + step + listedPacks.Length) % listedPacks.Length]);
    }

    private Dictionary PackRow(SongPack pack)
    {
        // Keep the key for an open group's breadcrumb when the language changes.
        string titleKey = pack.Kind >= PackKind.Artist && pack.Kind != PackKind.Source ? pack.Name : "";
        return new()
        {
            ["id"] = pack.Id, ["index"] = pack.Songs[0].Charts[0],
            ["title"] = titleKey.Length > 0 ? Tr(titleKey) : pack.Name, ["title_key"] = titleKey,
            ["cover_title"] = Title(source.Charts[pack.Songs[0].Charts[0]].Metadata),
            ["kind"] = (int)pack.Kind, ["songs"] = pack.Songs.Length, ["count"] = 0,
            ["four"] = pack.Four, ["five"] = pack.Five, ["seven"] = pack.Seven, ["nine"] = pack.Nine, ["dp"] = pack.Double,
            ["six"] = pack.Six, ["eight"] = pack.Eight, ["ten"] = pack.Ten, ["charts"] = pack.ChartCount
        };
    }

    public Dictionary Row(int position)
    {
        if (packRows.Length > 0) return PackRow(packRows[position]);
        var group = matches[position];
        var m = Selected(group.Charts[0]).Metadata;
        bool single = group.Charts.Length == 1;
        int count = Math.Min(group.Charts.Length, 6);
        float[] levels = new float[count];
        for (int i = 0; i < count; i++)
            levels[i] = (float)(Stars.Value(group.Charts[i]) ?? 0);
        Dictionary row = new()
        {
            ["id"] = group.Id, ["index"] = group.Charts[0], ["title"] = Title(m),
            ["artist"] = Artist(m), ["standalone"] = single,
            ["has_sv"] = single && Stars.HasSv(group.Charts[0], history) == true,
            ["count"] = group.Charts.Length, ["liked"] = history.Liked(source, group.Id),
            ["rating_ids"] = group.Charts[..count],
            ["levels"] = levels, ["msd"] = Algorithm == StarAlgorithm.Etterna
        };
        if (single)
        {
            var bms = m.Bms(AutoScratch);
            row["layout"] = bms.Manual ? bms.Label : $"{m.Keys ?? m.PlayKeys}K";
            row["version"] = m.Difficulty;
            AddPattern(row, group.Charts[0], m.Keys ?? m.PlayKeys);
        }
        return row;
    }

    private void AddPattern(Dictionary row, int index, int keys)
    {
        var (primary, secondary) = Stars.Labels(index);
        if (primary == PatternSkill.None) return;
        row["primary"] = SkillStats.NameFor(primary, keys);
        if (secondary != PatternSkill.None) row["secondary"] = SkillStats.NameFor(secondary, keys);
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
        return ChartDetails(index);
    }

    internal Dictionary ChartDetails(int index)
    {
        var chart = Selected(index);
        var m = chart.Metadata;
        var identity = SongHistory.Identity(chart);
        var scores = LayoutScores(chart, identity);
        var bms = m.Bms(AutoScratch);
        var rating = Stars.Get(index);
        double? level = rating?.Difficulty.Stars ?? Stars.Value(index);
        var system = rating?.Difficulty.Algorithm ?? Algorithm;
        int holds = (m.HoldCount ?? -1) - (bms.Automatic ? m.ScratchHolds : 0);
        int notes = (m.NoteCount ?? -1) - (bms.Automatic ? m.ScratchCount : 0);
        Dictionary details = new()
        {
            ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
            ["identity"] = identity,
            ["matched_rate"] = matchedRates != null && matchedRates.TryGetValue(index, out double rate) ? rate : 0,
            ["stable_ms"] = RoundPlan.ClampStable((m.Osu?.Stable?.LocalOffsetMs ?? 0) + (m.Osu?.Stable?.OnlineOffsetMs ?? 0)),
            ["end_ms"] = rating?.EndMs ?? m.EndTimeMs ?? m.Osu?.Stable?.TotalTimeMs ?? SongIndex.LengthMs(m),
            ["format"] = chart.FormatName,
            ["has_mines"] = rating?.HasMines == true,
            ["has_sv"] = Stars.HasSv(index, history) == true,
            ["sv_override"] = history.SvOverride(chart) switch { true => 1, false => 0, null => -1 },
            ["auto_scratch"] = bms.Automatic, ["scratch"] = bms.Manual,
            ["layout"] = bms == default ? $"{m.PlayKeys}K" : bms.Label,
            ["lanes"] = bms == default ? m.PlayKeys : bms.Lanes,
            ["has_art"] = HasCover(index),
            ["version"] = m.Difficulty, ["creator"] = m.Creator, ["keys"] = m.Keys ?? m.PlayKeys,
            ["od"] = m.Osu == null ? -1 : Math.Clamp(m.Osu.OverallDifficulty, 0, 10),
            ["hp"] = m.Osu == null ? -1 : Math.Clamp(m.Osu.DrainRate, 0, 10),
            ["play_level"] = m.PlayLevel ?? "",
            ["rank"] = m.BmsDifficulty?.Rank ?? -1, ["rank_percent"] = m.BmsDifficulty?.RankIsPercent == true,
            ["total"] = m.BmsDifficulty?.Total ?? -1,
            ["bms_rank"] = JudgementSource.From(m).BmsRank ?? -2, ["source_keys"] = m.Keys ?? 0,
            ["bms_percent"] = m.BmsDifficulty?.WindowPercent ?? -1,
            ["common_bpm"] = m.CommonBpm is > 0,
            ["bpm"] = m.CommonBpm is > 0 ? m.CommonBpm.Value : m.InitialBpm ?? 0, ["length"] = SongIndex.LengthMs(m) / 1000,
            ["taps"] = notes >= 0 && holds >= 0 ? Math.Max(0, notes - holds) : -1,
            ["holds"] = holds, ["level"] = level ?? 0,
            ["unit"] = level.HasValue ? RatingUnit(system, level.Value) :
                Stars.Pending(index) ? "pending" : "unrated",
            ["star_system"] = level.HasValue ? ChartDifficulty.Name(system) : "",
            ["source_level"] = SongIndex.Level(m), ["source_unit"] = m.Osu?.StarRating is > 0 ? "osu!" : m.Osu != null ? "OD" : "LV",
            ["nps"] = rating?.Difficulty.PeakNps ?? 0, ["jacks"] = rating?.Difficulty.Jacks ?? 0,
            ["chords"] = rating?.Difficulty.Chords ?? 0, ["ln_ratio"] = rating?.Difficulty.Holds ?? 0,
            ["grade"] = scores.MaxBy(x => x.Score)?.Grade ?? ""
        };
        AddPattern(details, index, m.Keys ?? m.PlayKeys);
        return details;
    }

    public async void RequestDetails(int index)
    {
        try
        {
            if (await enriched.SelectAsync(index, source.Charts[index]))
                EmitSignal(SignalName.DetailsLoaded, index);
        }
        catch (Exception ex) { IssueLog.Warn(ex); }
    }

    internal bool HasCover(int index) =>
        Selected(index) is { Background: not null } or { Sha256: null } || source.CoverOf(index) != null;

    public void KeepCovers(int[] thumbnails, int active) => covers.Retain(thumbnails, active);

    public bool ThumbnailPending(int index) => covers.ThumbnailPending(index);

    public Texture2D? Cover(int index, bool full)
    {
        var chart = Selected(index);
        if (chart.Background == null && source.CoverOf(index) is { } fallback)
            chart = chart with { Background = fallback };
        return covers.Get(index, full, chart, source);
    }

    public bool ToggleLike(int position) => history.Toggle(source, matches[position].Id);

    internal void Started(int index) => history.Played(source, source.GroupOf(index).Id);

    internal System.Collections.Generic.IReadOnlyList<LocalScore> LayoutScores(IndexedChart chart, string? identity = null)
    {
        var rows = history.For(identity ?? SongHistory.Identity(chart));
        if (!chart.Metadata.HasScratch || rows.Count == 0) return rows;
        var mode = chart.Metadata.Bms(AutoScratch);
        return rows.Where(row => row.Keys == mode.Lanes || mode.Automatic && row.Keys == 0).ToArray();
    }

    public bool FilterScoreMods { get; set; }
    public Dictionary Scores(int index, bool recent, int first, int size) =>
        ScorePage(index, recent, first, size, false);

    public Dictionary DisplayScores(int index, bool recent, int first, int size) =>
        ScorePage(index, recent, first, size, FilterScoreMods);

    private Dictionary ScorePage(int index, bool recent, int first, int size, bool filter)
    {
        var rows = LayoutScores(Selected(index));
        if (filter)
        {
            string fingerprint = ActiveMods.Fingerprint;
            rows = rows.Where(s => s.Fingerprint == fingerprint).ToArray();
        }
        var newest = rows.Reverse();
        var best = newest.MaxBy(s => s.Score);
        var sorted = recent ? newest : newest.OrderByDescending(s => s.Score);
        Array<Dictionary> displayed = [];
        foreach (var row in sorted.Skip(first).Take(size))
            displayed.Add(ScoreFields(row, ReferenceEquals(row, best)));
        return new() { ["total"] = rows.Count, ["rows"] = displayed };
    }

    internal Dictionary ScoreFields(LocalScore row, bool best) => new()
    {
        ["record_chart"] = row.Chart, ["record_ordinal"] = history.ScoreOrdinal(row),
        ["o2_score"] = row.O2JamScore ?? -1,
        ["grade"] = row.Grade, ["score"] = row.Score, ["accuracy"] = row.Accuracy * 100,
        ["combo"] = row.Combo, ["played"] = row.Played, ["mods"] = row.Mods,
        ["replay"] = row.ReplayId ?? "",
        ["preset"] = row.Configuration == null ? "" : ModSelection.Preset(row.Configuration),
        ["stars"] = row.Difficulty, ["star_system"] = ChartDifficulty.Name(row.StarSystem),
        ["unit"] = RatingUnit(row.StarSystem, row.Difficulty),
        ["judgement"] = row.JudgementLabel?.Replace("Neko", "YOKKO", StringComparison.Ordinal) ?? "YOKKO",
        ["best"] = best
    };

    private static void Cancel(ref CancellationTokenSource? request)
    {
        // The previous async handler owns disposal, even when a rescan replaces a filter.
        var previous = request;
        request = null;
        previous?.Cancel();
    }

    private void CloseLibrary()
    {
        Cancel(ref scan);
        CancelFilter();
        enriched.Clear();
        covers.Clear();
        StoreFocus();
        library?.Dispose();
        library = null;
    }

    public override void _ExitTree()
    {
        ReleaseCache();
        CloseLibrary();
        saving.GetAwaiter().GetResult();
        history?.FlushAsync().GetAwaiter().GetResult();
        if (history?.Error is { } error) IssueLog.Warn(error);
    }
}
