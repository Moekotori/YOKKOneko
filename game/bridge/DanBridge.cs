using System;
using System.Linq;
using System.Threading;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Library.Dans;
using YokkoNeko.Runtime;

namespace YokkoNeko.Bridge;

public partial class DanBridge : Node
{
    [Signal] public delegate void CoursesReadyEventHandler(string[] series, string error);

    private SongCatalog? catalog;
    private readonly DanDirectoryCache directories = new();
    private DanDirectory? directory;
    private DanProgress? history;
    private int[] matches = [];
    private ManiaModSet initial = ManiaModSet.Empty, mods = ManiaModSet.Empty;
    private CancellationTokenSource? pending;
    private DanEntry? selected;
    private bool Current => directory != null && catalog?.Charts == directory.Charts;

    public async void OpenCourses(SongCatalog source, ModBridge selection, JudgementBridge judgement)
    {
        CloseCourses();
        using var job = pending = new();
        var snapshot = source.Charts;
        var style = judgement.Request.Style;
        bool mobile = OS.HasFeature("mobile");
        initial = selection.Active;
        catalog = source;
        try
        {
            var list = await directories.OpenAsync(snapshot, style, mobile, job.Token);
            if (job != pending) return;
            if (snapshot != source.Charts) throw new InvalidOperationException("issue.library.changed");
            directory = list;
            history = new(list, source.History);
            string[] series = list.Entries.Select(e => e.Definition.Series).Distinct().ToArray();
            EmitSignal(SignalName.CoursesReady, series, "");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == job) EmitSignal(SignalName.CoursesReady, System.Array.Empty<string>(), FailureReason.Describe(e));
        }
        finally { if (pending == job) pending = null; }
    }

    public Vector2I FilterCourses(string query, int keys, string series, int focus)
    {
        if (!Current) return new(0, -1);
        selected = null;
        matches = directory!.Search(query, keys, series);
        int row = System.Array.FindIndex(matches, id => directory.Entries[id].Tracks.Any(t => t.Index == focus));
        return new(matches.Length, row);
    }

    public Array<Dictionary> ReadPage(int start, int limit)
    {
        Array<Dictionary> rows = [];
        if (!Current) return rows;
        int first = Math.Clamp(start, 0, matches.Length);
        for (int i = first; i < Math.Min(matches.Length, first + Math.Clamp(limit, 1, 12)); ++i)
        {
            var entry = directory!.Entries[matches[i]];
            var progress = history!.Read(entry);
            rows.Add(new()
            {
                ["row"] = i, ["index"] = entry.Tracks[0].Index,
                ["series"] = entry.Definition.Series, ["rank"] = entry.Definition.Rank,
                ["edition"] = entry.Edition, ["keys"] = entry.Keys,
                ["duration"] = entry.Tracks.Sum(t => (long)t.DurationMs),
                ["count"] = progress.Passed, ["required"] = entry.Rules.Required,
                ["status"] = entry.Rules.Completion(progress.Passed).ToString()
            });
        }
        return rows;
    }

    public Dictionary InspectCourse(int row)
    {
        if (!Current || (uint)row >= matches.Length)
        {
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
        result["missing"] = entry.Rules.Required - entry.Tracks.Length;
        Array<Dictionary> parts = [];
        for (int i = 0; i < entry.Songs.Length; ++i)
        {
            var part = DanReport.Song(entry.Songs[i], entry.Rules.Independent ? entry.Tracks[i].Number : i + 1);
            part["best"] = entry.Rules.Independent ? progress.Best[i] * 100 : -1;
            var track = entry.Tracks[entry.TrackSlot(i)];
            part["index"] = track.Index;
            part["has_art"] = catalog!.HasCover(track.Index);
            part["density"] = track.Density;
            part["duration"] = track.DurationMs;
            parts.Add(part);
        }
        result["songs"] = parts;
        return result;
    }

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
            mods = mods.With(option.Id, !mods.Contains(option.Id));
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
        var launch = history!.Start(selected, part, practice, mods);
        var details = catalog!.ChartDetails(launch.Index);
        details["dan_ticket"] = new DanTicket { Chart = directory!.Charts[launch.Index], Launch = launch };
        return details;
    }

    public void CloseCourses()
    {
        pending?.Cancel();
        pending = null;
        matches = [];
        selected = null;
        history = null;
        directory = null;
        catalog = null;
    }

    public override void _ExitTree() => CloseCourses();
}
