#if GODOT_WINDOWS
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
    private readonly SongCovers covers = new();
    private (int Index, IndexedChart? Chart) enriched = (-1, null);
    internal IndexedChart Selected(int index) => enriched.Index == index ? enriched.Chart! : source.Charts[index];
    internal SongHistory History => history;

    public override void _Ready()
    {
        covers.Loaded += (i, full, texture) => EmitSignal(SignalName.CoverLoaded, i, full, texture);
        covers.Missing += i => EmitSignal(SignalName.CoverLoaded, i, true, default(Variant));
    }

    public async void Scan(string path)
    {
        Cancel(ref scan);
        Cancel(ref search);
        Cancel(ref details);
        source = new([]);
        matches = [];
        packRows = [];
        covers.Clear();
        enriched = (-1, null);
        using var request = new CancellationTokenSource();
        scan = request;
        string message;
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        try
        {
            var result = await ChartScanner.ScanAsync(path, cancellationToken: request.Token);
            if (request.IsCancellationRequested) return;
            var (songs, records) = await Task.Run(() => (new SongIndex(result, request.Token),
                history ?? new SongHistory(directory, request.Token)), request.Token);
            if (request.IsCancellationRequested) return;
            source = songs;
            history = records;
            message = songs.Charts.Length == 0 ? Tr("select.no_supported") : records.Error ?? "";
            if (!result.IsComplete || result.Issues.Count > 0)
            {
                var reason = result.Issues.FirstOrDefault()?.Reason ?? message;
                message = Tr("select.incomplete") + (reason.Length == 0 ? "" : $"  ·  {reason}");
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex) { message = ex.Message; }
        if (request.IsCancellationRequested) return;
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

    public Array<Dictionary> PackSongs(int position, int limit)
    {
        Array<Dictionary> samples = [];
        foreach (var song in packRows[position].Songs.Take(limit))
        {
            int index = song.Charts[0];
            var m = source.Charts[index].Metadata;
            samples.Add(new()
            {
                ["id"] = song.Id, ["index"] = index, ["title"] = Title(m), ["artist"] = Artist(m),
                ["count"] = song.Charts.Length, ["keys"] = m.Keys!.Value, ["version"] = m.Difficulty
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
            ["format"] = chart.FormatName,
            ["has_art"] = chart.Background != null || source.CoverOf(index) != null || chart.Sha256 == null,
            ["version"] = m.Difficulty, ["creator"] = m.Creator, ["keys"] = m.Keys!.Value,
            ["bpm"] = m.CommonBpm ?? m.InitialBpm ?? 0, ["length"] = (m.PlayableLengthMs ?? m.EndTimeMs ?? 0) / 1000,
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
        history?.FlushAsync().GetAwaiter().GetResult();
        if (history?.Error is { } error) GD.PushWarning(error);
    }
}
#endif
