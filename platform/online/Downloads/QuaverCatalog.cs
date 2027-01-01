using System.Globalization;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class QuaverCatalog
{
    private const string Api = "https://api.quavergame.com/v2/";

    public static async Task<ChartPage> Search(ChartHttp http, ChartQuery query, int page, CancellationToken token)
    {
        int status = query.ListingStatus == "ranked" ? 2 : 1;
        var url = $"{Api}mapset/search?limit={ChartFeed.PageSize}&page={page}&show_explicit=false&ranked_status={status}";
        if (query.SearchKeyword.Length != 0) url += "&search=" + Uri.EscapeDataString(query.SearchKeyword);
        if (query.Keys != 0) url += "&mode=" + (query.Keys == 4 ? "1" : "2");
        void Bounds(string field, ChartRange range)
        {
            if (range.Min is double min) url += $"&min_{field}=" + Math.Floor(min).ToString(CultureInfo.InvariantCulture);
            if (range.Max is double max) url += $"&max_{field}=" + Math.Ceiling(max + .01).ToString(CultureInfo.InvariantCulture);
        }
        Bounds("difficulty_rating", new(query.Minimum, query.Maximum));
        Bounds("bpm", query.Tempo);
        Bounds("length", query.Length);
        using var response = await http.JsonAsync(url, token);
        var root = response.RootElement;
        var items = root.Field("mapsets").Rows().Take(ChartFeed.PageSize)
            .Select(set => Offer(set, query, status, 0)).OfType<ChartOffer>().ToArray();
        return new(items, (page + 1L) * ChartFeed.PageSize < root.Integer("total") ? page + 1 : -1);
    }

    public static async Task<ChartPage> Lookup(ChartHttp http, ChartQuery query, int setId, int mapId, CancellationToken token)
    {
        if (setId == 0)
        {
            using var detail = await http.JsonAsync($"{Api}map/{mapId}", token);
            var map = detail.RootElement.Field("map");
            setId = map.Integer("mapset_id");
            if (setId <= 0 || map.Integer("id") != mapId) return new([]);
        }
        using var response = await http.JsonAsync($"{Api}mapset/{setId}", token);
        var set = response.RootElement.Field("mapset");
        if (set.Integer("id") != setId) return new([]);
        int status = query.Status switch { "ranked" => 2, "unranked" => 1, _ => 0 };
        return Offer(set, query, status, mapId) is { } item ? new([item]) : new([]);
    }

    private static ChartOffer? Offer(JsonElement set, ChartQuery query, int status, int mapId)
    {
        int id = set.Integer("id");
        if (id <= 0 || set.Field("is_visible").ValueKind == JsonValueKind.False ||
            set.Field("is_explicit").ValueKind == JsonValueKind.True || set.Field("maps").ValueKind != JsonValueKind.Array)
            return null;
        var maps = new List<ChartDifficulty>();
        int? commonStatus = null;
        foreach (var row in set.Field("maps").Rows())
        {
            int keys = row.Integer("game_mode") switch { 1 => 4, 2 => 7, _ => 0 };
            int child = row.Integer("id");
            if (keys == 0 || child <= 0 || mapId > 0 && child != mapId ||
                row.Integer("mapset_id") != id || status > 0 && row.Integer("ranked_status") != status ||
                row.Field("has_scratch_key").ValueKind == JsonValueKind.True) continue;
            double rating = Math.Round(row.Number("difficulty_rating"), 2, MidpointRounding.AwayFromZero);
            double bpm = row.Number("bpm");
            int seconds = row.Integer("length") / 1000;
            int notes = row.Integer("count_hitobject_normal") + row.Integer("count_hitobject_long");
            string name = row.Text("difficulty_name");
            int? holds = row.HoldCount("count_hitobject_normal", "count_hitobject_long");
            if (query.Matches(keys, rating, bpm, seconds, notes, name: name, holds: holds))
            {
                int rank = row.Integer("ranked_status");
                commonStatus = commonStatus == null || commonStatus == rank ? rank : 0;
                maps.Add(new(keys, rating, child, name, bpm, seconds, Notes: notes, Holds: holds));
            }
        }
        if (maps.Count == 0) return null;
        var page = $"https://quavergame.com/mapsets/{id}" + (mapId > 0 ? $"/maps/{mapId}" : "");
        return new(ChartFormat.Quaver, set.Text("title"), set.Text("artist"), set.Text("creator_username"), "",
            [new("Quaver", new Uri($"https://quavergame.com/download/mapset/{id}"))], new(page), id, mapId)
        {
            Difficulties = maps.ToArray(), Filtered = true, PackageMd5 = set.Text("package_md5"),
            Tags = set.Text("tags"), Origin = set.Text("source"),
            Status = commonStatus switch { 2 => "ranked", 1 => "unranked", _ => "" },
            Thumbnail = new Uri($"https://cdn.quavergame.com/mapsets/{id}.jpg")
        };
    }
}
