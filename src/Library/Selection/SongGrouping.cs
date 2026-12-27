using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

internal static class SongGrouping
{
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

    public static SongPack[]? Build(SongIndex index, PackKind kind, SongStars stars, SongHistory history, CancellationToken token)
    {
        var collections = history.Shelves.Collections;
        if (kind < PackKind.Artist && (kind != PackKind.Collection || collections.Count == 0)) return null;
        var result = new List<SongPack>();
        var rows = new SortedDictionary<string, List<SongGroup>>(StringComparer.OrdinalIgnoreCase);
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
            foreach (var part in song.Charts.SelectMany(Labels).GroupBy(pair => pair.label, pair => pair.id, StringComparer.OrdinalIgnoreCase))
            {
                if (!rows.TryGetValue(part.Key, out var list)) rows[part.Key] = list = [];
                list.Add(part.Count() == song.Charts.Length ? song : song with { Charts = part.ToArray() });
            }
        }
        int next = index.Packs.Length;
        foreach (var pair in rows.OrderBy(p => Sort(p.Key)))
            result.Add(SongPack.Create(next++, pair.Key, kind, pair.Value.ToArray(), index));
        return result.ToArray();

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

        static string Initial(string name) => name.FirstOrDefault() switch
        {
            >= '0' and <= '9' => "0-9",
            char c when char.IsAsciiLetter(c) => char.ToUpperInvariant(c).ToString(),
            _ => "Other symbols"
        };

        IEnumerable<(string label, int id)> Labels(int id)
        {
            var chart = index.Charts[id];
            if (memberships != null)
            {
                foreach (var name in memberships[SongHistory.Identity(chart)]) yield return (name, id);
                yield break;
            }
            var m = chart.Metadata;
            if (kind == PackKind.Stars) stars.Resolve(id, token);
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
            yield return (string.IsNullOrWhiteSpace(key) ? "Unknown" : key, id);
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
