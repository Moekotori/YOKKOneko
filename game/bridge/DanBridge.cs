using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;
using YokkoNeko.Runtime;
using ChartOffer = YokkoNeko.Runtime.Downloads.ChartOffer;

namespace YokkoNeko.Bridge;

public partial class DanBridge : Node
{
    [Signal] public delegate void CoursesReadyEventHandler(string[] series, string error);
    [Signal] public delegate void RatingsReadyEventHandler(Array<Dictionary> ratings);
    [Signal] public delegate void CourseRatingReadyEventHandler(int index, Dictionary rating);

    private SongCatalog? catalog;
    private readonly DanPageRatings pageRatings = new();
    private DanDirectory? directory;
    private DanProgress? history;
    private int[] matches = [];
    private DanDownloadShelf? shelf;
    private DanImportSnapshot? importing;
    private ManiaModSet initial = ManiaModSet.Empty, mods = ManiaModSet.Empty;
    private CancellationTokenSource? pending;
    private CancellationTokenSource? ratingJob;
    private DanEntry? selected;
    private bool Current => directory != null && catalog?.Charts == directory.Charts;

    public async void OpenCourses(SongCatalog source, ModBridge selection, JudgementBridge judgement)
    {
        CloseCourses();
        using var job = pending = new();
        var snapshot = source.Charts;
        var style = judgement.Request.Regular.Style;
        bool mobile = OS.HasFeature("mobile");
        initial = selection.Active;
        catalog = source;
        try
        {
            var list = await source.Courses.OpenAsync(snapshot, style, mobile, job.Token,
                ProjectSettings.GlobalizePath("user://song-select/tables"),
                ProjectSettings.GlobalizePath("user://song-select/index"));
            if (job != pending) return;
            if (snapshot != source.Charts) throw new InvalidOperationException("issue.library.changed");
            directory = list;
            history = new(list, source.History);
            shelf = new(list);
            EmitSignal(SignalName.CoursesReady, list.Series(0), "");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == job) EmitSignal(SignalName.CoursesReady, System.Array.Empty<string>(), FailureReason.Describe(e));
        }
        finally { if (pending == job) pending = null; }
    }

    public string[] CourseSeries(int keys) => Current ? directory!.Series(keys) : [];
    public int FilterPacks(string query, int keys, string series, string availability = "") =>
        Current ? shelf!.Filter(query, keys, series, availability) : 0;
    public Array<Dictionary> ReadPackMaps(int setId) => Current ? shelf!.Maps(setId) : [];
    public Array<Dictionary> ReadPacks(int first, int count) => Current ? shelf!.Page(first, count) : [];
    public void RememberCourses(int inspecting) =>
        importing = Current ? new DanImportSnapshot(directory!, inspecting) : null;

    public Dictionary RecognizedCourses(string query, int keys, string series)
    {
        var before = importing;
        importing = null;
        if (before == null || !Current) return new();
        var result = before.Compare(directory!, query, keys, series);
        return new()
        {
            ["focus"] = result.Grade, ["chart"] = result.Chart, ["improved"] = result.Improved, ["completed"] = result.Completed,
            ["silent"] = result.Silent, ["outside"] = result.Outside
        };
    }

    public int MissingGradePosition(int id) => Current ? shelf!.Position(id) : -1;
    public int[] MissingSets() => Current ? shelf!.Batch : [];
    public int MissingPackageCount() => Current ? shelf!.PackageCount : 0;
    public bool BmsPacks() => Current && shelf!.BmsOnly;
    public int PackForKey(string key) => shelf?.ForKey(key) ?? 0;
    internal ChartOffer[] GradeOffers(int id, int slot) => Current ? shelf!.Offers(id, slot) : [];
    public bool HasCourses(int setId) => Current && (setId < 0
        ? directory!.Bms.Find(setId)?.Complete == true : directory!.Packs.HasCourses(setId));

    public Vector2I FilterCourses(string query, int keys, string series, int focus, int setId = 0)
    {
        ratingJob?.Cancel();
        pageRatings.Cancel();
        if (!Current) return new(0, -1);
        selected = null;
        matches = directory!.Search(query, keys, series);
        int row = System.Array.FindIndex(matches, id => setId < 0 ? directory.Entries[id].BmsId == setId :
            directory.Entries[id].Tracks.Any(t => setId > 0 ? directory.Packs.Contains(setId, t.Index) : t.Index == focus));
        return new(matches.Length, row);
    }

    public Array<Dictionary> ReadPage(int start, int limit, int focus = -1)
    {
        pageRatings.Cancel();
        Array<Dictionary> rows = [];
        if (!Current) return rows;
        int first = Math.Clamp(start, 0, matches.Length);
        for (int i = first; i < Math.Min(matches.Length, first + Math.Clamp(limit, 1, 12)); ++i)
        {
            var entry = directory!.Entries[matches[i]];
            var progress = history!.Read(entry);
            var active = i == focus && selected?.Tracks == entry.Tracks ? mods : entry.Rules.ResolveMods(initial);
            var ready = pageRatings.TryRead(matches[i], entry, active, i == focus, out var rating);
            rows.Add(new()
            {
                ["row"] = i, ["course"] = matches[i], ["index"] = entry.Tracks[0].Index,
                ["rating"] = ready ? Rating(rating) : new Dictionary { ["unit"] = "pending", ["level"] = 0.0 },
                ["average"] = entry.Tracks.Length > 1, ["msd"] = catalog!.Algorithm == StarAlgorithm.Etterna,
                ["series"] = entry.Definition.Series, ["rank"] = entry.Definition.Rank,
                ["edition"] = entry.Edition, ["keys"] = entry.Keys,
                ["songs"] = entry.Songs.Length,
                ["duration"] = entry.Tracks.Sum(t => (long)t.DurationMs),
                ["count"] = progress.Passed, ["required"] = entry.Rules.Required,
                ["status"] = entry.Rules.Completion(progress.Passed).ToString()
            });
        }
        pageRatings.Load(catalog!.Stars, (index, rating) =>
        {
            if (Current) EmitSignal(SignalName.CourseRatingReady, index, Rating(rating));
        });
        return rows;
    }

    public Dictionary InspectCourse(int row)
    {
        if (!Current || (uint)row >= matches.Length)
        {
            ratingJob?.Cancel();
            selected = null;
            return new();
        }
        var entry = directory!.Entries[matches[row]];
        if (selected?.Tracks != entry.Tracks)
        {
            selected = entry;
            mods = entry.Rules.ResolveMods(initial);
        }
        return Describe(selected);
    }

    public Dictionary ChooseHalo(bool active)
    {
        if (selected == null || !Current) return new();
        var definition = selected.Definition with { Rules = selected.Rules.WithHalo(active) };
        selected = selected with { Definition = definition };
        return Describe(selected);
    }

    private Dictionary Describe(DanEntry entry)
    {
        var progress = history!.Read(entry);
        var result = DanReport.Rule(entry.Rules);
        result["name"] = entry.Name;
        result["series"] = entry.Definition.Series;
        result["rank"] = entry.Definition.Rank;
        result["duration"] = entry.Tracks.Sum(t => (long)t.DurationMs);
        result["edition"] = entry.Edition;
        result["keys"] = entry.Keys;
        result["ready"] = progress.Prerequisite;
        result["next"] = progress.Next;
        result["count"] = progress.Passed;
        result["best"] = progress.Best.Max() * 100;
        result["mods"] = ModState();
        result["expected"] = entry.Definition.ExpectedSongs;
        result["missing"] = Math.Max(0, entry.Rules.Required - entry.Tracks.Length);
        var records = DanSongHistory.Read(directory!, catalog!.History, entry, progress);
        Array<Dictionary> parts = [];
        for (int i = 0; i < entry.Songs.Length; ++i)
        {
            var part = DanReport.Song(entry.Songs[i], entry.Rules.Independent ? entry.Tracks[i].Number : i + 1);
            part["best"] = records[i].Accuracy < 0 ? -1 : records[i].Accuracy * 100;
            part["passed"] = records[i].Passed;
            var track = entry.Tracks[entry.TrackSlot(i)];
            part["index"] = track.Index;
            part["separate"] = entry.Rules.SeparateFiles;
            part["has_art"] = catalog!.HasCover(track.Index);
            part["density"] = track.Density;
            part["duration"] = track.DurationMs;
            parts.Add(part);
        }
        result["songs"] = parts;
        RequestRatings(entry, mods);
        return result;
    }

    private async void RequestRatings(DanEntry entry, ManiaModSet active)
    {
        ratingJob?.Cancel();
        using var job = ratingJob = new();
        var stars = catalog!.Stars;
        ChartDifficulty?[] results;
        try
        {
            // Skip intermediate selections while paging through the directory.
            await Task.Delay(75, job.Token);
            results = await Task.Run(() => DanRatings.Calculate(entry, stars, active, job.Token), job.Token);
        }
        catch (OperationCanceledException) when (job.IsCancellationRequested) { return; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (job.IsCancellationRequested) return;
            IssueLog.Warn(ex);
            results = new ChartDifficulty?[entry.Songs.Length];
        }
        finally { if (ratingJob == job) ratingJob = null; }
        if (job.IsCancellationRequested || !Current) return;
        Array<Dictionary> rows = [];
        foreach (var result in results) rows.Add(Rating(result));
        EmitSignal(SignalName.RatingsReady, rows);
    }

    private static Dictionary Rating(ChartDifficulty? result) => new()
    {
        ["level"] = result?.Stars ?? 0,
        ["unit"] = result is { } d ? SongCatalog.RatingUnit(d.Algorithm, d.Stars) : "unrated",
        ["star_system"] = result is { } rating ? ChartDifficulty.Name(rating.Algorithm) : ""
    };

    private Dictionary ModState()
    {
        var allowed = OsuManiaModParityCatalog.NativeMania.Where(m => selected!.Rules.Allows(m.Id));
        return new()
        {
            ["allowed"] = allowed.Select(m => m.Acronym).ToArray(),
            ["active"] = mods.Acronyms.ToArray(), ["rate"] = mods.PlaybackRate,
            ["excluded"] = string.Join("  ", initial.Mods.Except(selected!.Rules.ResolveMods(initial).Mods)
                .Select(m => OsuManiaModParityCatalog.Get(m).Acronym))
        };
    }

    public Dictionary ToggleAllowed(string code)
    {
        if (selected == null) return new();
        var option = OsuManiaModParityCatalog.NativeMania.FirstOrDefault(m => m.Acronym == code);
        if (option != null && selected.Rules.Allows(option.Id))
        {
            mods = mods.With(option.Id, !mods.Contains(option.Id));
            RequestRatings(selected, mods);
        }
        return ModState();
    }

    public Vector2I PreviewSong(SongPreview preview, int part)
    {
        if (!Current || selected == null || (uint)part >= selected.Songs.Length) return default;
        int index = selected.Tracks[selected.TrackSlot(part)].Index;
        var (start, end) = selected.PreviewRange(part, catalog!.Selected(index).Metadata.PreviewTimeMs);
        preview.ListenFrom(index, mods, start);
        return new(start, end);
    }

    public Dictionary StartCourse(int part, bool practice)
    {
        if (!Current || selected == null || (uint)part >= selected.Songs.Length) return new();
        ratingJob?.Cancel();
        pageRatings.Cancel();
        return Ticket(history!.Start(selected, part, practice, mods));
    }

    public Dictionary AdvanceCourse(PlayBridge round, bool retry)
    {
        if (!Current || selected?.Rules.Sequential != true) return new();
        var launch = round.BmsStage(history!, selected, retry);
        return launch == null ? new() : Ticket(launch);
    }

    private Dictionary Ticket(DanLaunch launch)
    {
        var details = catalog!.ChartDetails(launch.Index);
        details["dan_ticket"] = new DanTicket { Chart = directory!.Charts[launch.Index], Launch = launch };
        return details;
    }

    public void CloseCourses()
    {
        pageRatings.Clear();
        ratingJob?.Cancel();
        pending?.Cancel();
        pending = null;
        matches = [];
        shelf = null;
        selected = null;
        history = null;
        directory = null;
        catalog = null;
    }

    public override void _ExitTree() => CloseCourses();
}
