using System.Globalization;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class OsuCatalog
{
    public static async Task<ChartPage> Search(ChartHttp http, ChartQuery query, int offset, CancellationToken token)
    {
        // The directory understands cs and strict star comparisons inside q. Ask for a slightly
        // wider interval, then verify the key count and displayed rating on the same difficulty.
        var terms = new List<string>();
        if (query.Text.Length != 0) terms.Add(query.Text);
        if (query.Keys != 0) terms.Add($"cs={query.Keys}");
        string Number(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        if (query.Minimum is > 0 and double min) terms.Add("stars>" + Number(min - .01));
        if (query.Maximum is double max) terms.Add("stars<" + Number(max + .01));
        string filter = query.Text.Length == 0 ? "&status=1" : "";
        if (terms.Count > 0) filter += "&q=" + Uri.EscapeDataString(string.Join(' ', terms));

        int batch = query.Filtered ? ChartFeed.PageSize * 2 : ChartFeed.PageSize;
        using var response = await http.JsonAsync(
            $"https://catboy.best/api/v2/search?mode=3&limit={batch}&offset={offset}{filter}", token);
        var sets = response.RootElement;
        var items = new List<ChartOffer>();
        int consumed = 0;
        foreach (var set in sets.Rows().Take(batch))
        {
            consumed++;
            if (set.Integer("id") <= 0 || set.Field("availability").Field("download_disabled").ValueKind == JsonValueKind.True ||
                set.Field("beatmaps").ValueKind != JsonValueKind.Array) continue;
            var maps = set.Field("beatmaps").Rows().Where(m => m.Text("mode") == "mania" &&
                m.Field("convert").ValueKind != JsonValueKind.True && m.Number("cs") is 4 or 7)
                .Select(m => Difficulty(m, false)).Where(m => query.Matches(m.Keys, m.Rating)).ToArray();
            if (maps.Length == 0) continue;
            items.Add(Offer(set, set.Integer("id"), 0, maps, false, query.Filtered));
            if (items.Count == ChartFeed.PageSize) break;
        }
        bool more = consumed < sets.GetArrayLength() || consumed == batch;
        return new(items.ToArray(), more ? offset + consumed : -1);
    }

    public static async Task<ChartPage> Lookup(ChartHttp http, ChartQuery query, int setId, int beatmapId, CancellationToken token)
    {
        string lookup = setId > 0 ? $"K={setId}&T=0" : $"K={beatmapId}&T=1";
        using var response = await http.JsonAsync("https://api.sayobot.cn/v2/beatmapinfo?" + lookup, token);
        var set = response.RootElement.Field("data");
        int id = set.Integer("sid");
        if (id <= 0 || setId > 0 && id != setId) return new([]);
        var maps = set.Field("bid_data").Rows().Where(m => m.Integer("mode") == 3 &&
            m.Number("CS") is 4 or 7 && (beatmapId <= 0 || m.Integer("bid") == beatmapId))
            .Select(m => Difficulty(m, true)).ToArray();
        if (maps.Length == 0) throw new DownloadException("no_mania");
        maps = Array.FindAll(maps, m => query.Matches(m.Keys, m.Rating));
        return maps.Length == 0 ? new([]) : new([Offer(set, id, beatmapId, maps, true, query.Filtered)]);
    }

    private static ChartDifficulty Difficulty(JsonElement m, bool sayo) =>
        new(m.Integer(sayo ? "CS" : "cs"), Math.Round(m.Number(sayo ? "star" : "difficulty_rating"), 2, MidpointRounding.AwayFromZero),
            m.Integer(sayo ? "bid" : "id"), m.Text("version"), m.Number("bpm"), m.Integer(sayo ? "length" : "total_length"));

    private static ChartOffer Offer(JsonElement set, int id, int beatmap, ChartDifficulty[] maps, bool sayo, bool filtered)
    {
        var page = $"https://osu.ppy.sh/beatmapsets/{id}" + (beatmap > 0 ? $"#mania/{beatmap}" : "");
        return new(ChartFormat.OsuMania, set.Prefer(sayo ? "titleU" : "title_unicode", "title"),
            set.Prefer(sayo ? "artistU" : "artist_unicode", "artist"), set.Text("creator"), "",
            new($"https://dl.sayobot.cn/beatmaps/download/full/{id}"), new(page), id, beatmap)
        {
            Difficulties = maps, Filtered = filtered
        };
    }
}
