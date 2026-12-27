using System.Collections.Immutable;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

internal sealed class SongGrouping(SongIndex index)
{
    private static readonly string[] initials = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString()).ToArray();
    // Only the most recent unfiltered grouping is useful while editing a search.
    private sealed record View(PackKind Kind, SongPack[] Packs, ImmutableDictionary<string, ImmutableHashSet<string>>? Collections);
    private View? recent;

    public static string Status(ChartMetadata m) => (m.Osu?.OnlineStatus ?? (m.Osu?.Stable?.RankedStatus switch
    {
        4 => 1, 5 => 2, 6 => 3, 7 => 4, 2 => -1, 3 => 0, _ => -3
    })) switch
    {
        1 => "Ranked", 2 => "Approved", 3 => "Qualified", 4 => "Loved", 0 => "Pending",
        -1 => "WIP", -2 => "Graveyard", -4 => "Locally modified", _ => "Unknown"
    };

    public static long Added(IndexedChart chart) =>
        chart.Metadata.Osu?.AddedUtcTicks is > 0 and var ticks ? ticks : chart.LastWriteUtcTicks;

    public static long Played(IndexedChart chart, SongHistory? history)
    {
        var osu = chart.Metadata.Osu;
        long time = Math.Max(osu?.PlayedUtcTicks ?? 0, osu?.Stable is { Unplayed: false } s ? Math.Max(1, s.LastPlayedTicks) : 0);
        if (history != null && (chart.OsuMd5 ?? chart.Sha256) != null && history.For(SongHistory.Identity(chart)) is { Count: > 0 } scores)
            time = Math.Max(time, DateTime.UnixEpoch.Ticks + scores[^1].Played * TimeSpan.TicksPerSecond);
        return time;
    }

    public SongPack[]? Build(PackKind kind, SongStars stars, SongHistory history, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var collections = history.Shelves.Collections;
        if (kind < PackKind.Artist && (kind != PackKind.Collection || collections.Count == 0)) return null;
        // Date buckets, ratings and play history can change independently of this index.
        bool reusable = kind is PackKind.Artist or PackKind.Creator or PackKind.Title or PackKind.Source
            or PackKind.Keys or PackKind.Length or PackKind.Bpm or PackKind.Ranked or PackKind.Status or PackKind.Collection;
        var membership = kind == PackKind.Collection ? collections : null;
        if (reusable && Volatile.Read(ref recent) is { } view && view.Kind == kind && view.Collections == membership)
            return view.Packs;

        var result = new List<SongPack>();
        var rows = new SongBuckets(index);
        ILookup<string, string>? memberships = null;
        if (kind == PackKind.Collection)
        {
            result.AddRange(index.Packs.Where(p => p.Kind == kind));
            memberships = collections.SelectMany(pair => pair.Value.Select(id => (id, pair.Key))).ToLookup(x => x.id, x => x.Key);
        }
        var today = DateTime.UtcNow;
        foreach (var song in index.Groups)
        {
            token.ThrowIfCancellationRequested();
            foreach (int id in song.Charts)
            {
                if (memberships == null) rows.Add(Label(id), id);
                else
                    foreach (var name in memberships[SongHistory.Identity(index.Charts[id])])
                        rows.Add(name, id);
            }
            rows.Finish(song);
        }
        rows.AppendTo(result, kind, Sort, token);
        var packs = result.ToArray();
        if (reusable) Volatile.Write(ref recent, new View(kind, packs, membership));
        return packs;

        int Sort(string key) => kind switch
        {
            PackKind.Ranked => int.TryParse(key, out int year) ? -year : 0,
            PackKind.Added or PackKind.LastPlayed => key switch
            {
                "Today" => 0, "Yesterday" => 1, "Last 7 days" => 2, "Last 30 days" => 3,
                "1 month ago" => 4, "2 months ago" => 5, "3 months ago" => 6, "4 months ago" => 7,
                "Older" => 8, _ => 9
            },
            PackKind.Length => key.EndsWith('+') ? 1 : 0,
            PackKind.Bpm or PackKind.Stars => key.StartsWith('<') ? -1 : key.EndsWith('+') ? 1 : 0,
            PackKind.Artist or PackKind.Title or PackKind.Creator => key == "Other symbols" ? 1 : 0,
            PackKind.Grade => key switch { "SS" => 0, "S" => 1, "A" => 2, "B" => 3, "C" => 4, "D" => 5, _ => 6 },
            _ => 0
        };

        static string Initial(string name) => (name.Length == 0 ? '\0' : name[0]) switch
        {
            >= '0' and <= '9' => "0-9",
            char c when char.IsAsciiLetter(c) => initials[char.ToUpperInvariant(c) - 'A'],
            _ => "Other symbols"
        };

        string Label(int id)
        {
            var chart = index.Charts[id];
            var m = chart.Metadata;
            if (kind == PackKind.Stars && stars.NeedsRating(id)) stars.Resolve(id, token);
            string? key = kind switch
            {
                PackKind.Artist => Initial(m.Artist), PackKind.Creator => Initial(m.Creator), PackKind.Source => m.Osu?.Source,
                PackKind.Title => Initial(m.Title),
                PackKind.Keys => SongText.Width(m.Keys ?? 0),
                PackKind.Favourites => history.Liked(index, index.GroupOf(id).Id) ? "Favourites" : "Other songs",
                PackKind.Grade => history.For(SongHistory.Identity(chart)).MaxBy(s => s.Score)?.Grade ?? "Unplayed",
                PackKind.Ranked => m.Osu?.RankedUtcTicks is > 0 and var ranked && ranked <= DateTime.MaxValue.Ticks
                    ? new DateTime(ranked).Year.ToString() : "Unranked",
                PackKind.Length => SongIndex.LengthMs(m) switch
                {
                    > 600000 => "10:00+", > 300000 => "≤ 10:00", > 0 and var ms => $"≤ {Math.Ceiling(ms / 60000):00}:00",
                    _ => null
                },
                PackKind.Added => Date(Added(chart)),
                PackKind.LastPlayed => Date(Played(chart, history)),
                PackKind.Status => Status(m),
                PackKind.Bpm => (m.CommonBpm ?? m.InitialBpm) switch
                {
                    < 60 => "< 60 BPM", >= 300 => "300 BPM+",
                    double bpm => $"{(int)bpm / 10 * 10:000}–{(int)bpm / 10 * 10 + 9:000} BPM", _ => null
                },
                PackKind.Stars when stars.Algorithm == StarAlgorithm.Etterna => stars.Value(id) switch
                {
                    < 1 => "< 1 MSD", >= 50 => "50 MSD+", double value => $"{(int)value:00} MSD", _ => null
                },
                PackKind.Stars => stars.Value(id) switch
                {
                    < 1 => "< 1 ★", >= 15 => "15 ★+", double value => $"{(int)value:00} ★", _ => null
                },
                _ => null
            };
            return string.IsNullOrWhiteSpace(key) ? "Unknown" : key;
        }
        string Date(long ticks) => ticks <= 0 || ticks > DateTime.MaxValue.Ticks
            ? kind == PackKind.LastPlayed ? "Unplayed" : "Unknown"
            : (today - new DateTime(ticks)).Days switch
            {
                <= 0 => "Today", 1 => "Yesterday", < 7 => "Last 7 days", < 30 => "Last 30 days",
                < 60 => "1 month ago", < 90 => "2 months ago", < 120 => "3 months ago", < 150 => "4 months ago", _ => "Older"
            };
    }
}
