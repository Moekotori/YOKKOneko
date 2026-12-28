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
        if (query.SearchKeyword.Length != 0) terms.Add(query.SearchKeyword);
        if (query.Keys != 0) terms.Add($"cs={query.Keys}");
        string Number(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        if (query.Minimum is > 0 and double min) terms.Add("stars>" + Number(min - .01));
        if (query.Maximum is double max) terms.Add("stars<" + Number(max + .01));
        string filter = StatusId(query.ListingStatus) is int status ? $"&status={status}" : "";
        if (terms.Count > 0) filter += "&q=" + Uri.EscapeDataString(string.Join(' ', terms));

        // The listing service does not consistently apply time, tempo and object counts.
        // Check the returned difficulties and refill a sparse page with a bounded number of requests.
        int batches = query.Tempo.Active || query.Length.Active || query.Notes.Active ||
            query.Fields.Count > 0 || query.LongNotePercent.Active ? 3 : 1;
        int batch = ChartFeed.PageSize + (query.DifficultyFiltered ? 16 : 8);
        var items = new List<ChartOffer>();
        for (int request = 0; request < batches; request++)
        {
            using var response = await http.JsonAsync(
                $"https://catboy.best/api/v2/search?mode=3&limit={batch}&offset={offset}{filter}", token);
            var sets = response.RootElement;
            int consumed = 0;
            foreach (var set in sets.Rows().Take(batch))
            {
                consumed++;
                if (set.Integer("id") <= 0 || set.Field("availability").Field("download_disabled").ValueKind == JsonValueKind.True ||
                    set.Field("beatmaps").ValueKind != JsonValueKind.Array ||
                    query.ListingStatus != "all" && set.Text("status") is { Length: > 0 } state && state != query.ListingStatus)
                    continue;
                var maps = Difficulties(set, query);
                if (maps.Length == 0) continue;
                var offer = Offer(set, set.Integer("id"), 0, maps, false, query.DifficultyFiltered);
                if (!query.MatchesListing(offer)) continue;
                items.Add(offer);
                if (items.Count == ChartFeed.PageSize) break;
            }
            offset += consumed;
            if (consumed == sets.GetArrayLength() && consumed < batch) return new(items.ToArray());
            if (items.Count == ChartFeed.PageSize) break;
        }
        return new(items.ToArray(), offset);
    }

    private static readonly string[] StatusNames = ["graveyard", "wip", "pending", "ranked", "approved", "qualified", "loved"];

    private static int? StatusId(string value) =>
        Array.IndexOf(StatusNames, value) is >= 0 and var index ? index - 2 : null;

    private static string Status(JsonElement set, bool sayo)
    {
        if (!sayo) return set.Text("status");
        return int.TryParse(set.Field("approved").ToString(), out int code) && code >= -2 && code < StatusNames.Length - 2
            ? StatusNames[code + 2] : "";
    }

    private static bool ValidKeys(double cs) =>
        cs is >= 1 and <= ChartMetadata.MaxManiaKeys && cs == Math.Truncate(cs);

    private static bool Matches(ChartQuery query, ChartDifficulty map) =>
        query.Matches(map.Keys, map.Rating, map.Bpm, map.Seconds, map.Notes, name: map.Name, holds: map.Holds);

    private static ChartDifficulty[] Difficulties(JsonElement set, ChartQuery query, int beatmapId = 0) =>
        set.Field("beatmaps").Rows().Where(m => m.Text("mode") == "mania" &&
            m.Field("convert").ValueKind != JsonValueKind.True && ValidKeys(m.Number("cs")) &&
            (beatmapId == 0 || m.Integer("id") == beatmapId))
            .Select(m => Difficulty(m, false, set.Number("bpm"))).Where(m => Matches(query, m)).ToArray();

    public static async Task<ChartPage> Lookup(ChartHttp http, ChartQuery query, int setId, int beatmapId, CancellationToken token)
    {
        try { return await Sayobot(http, query, setId, beatmapId, token); }
        catch (Exception ex) when (setId > 0 && !token.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or DownloadException { Message: "service" or "busy" })
        {
            // A pack's song IDs remain usable if the regular metadata service is unavailable.
            using var response = await http.JsonAsync($"https://mirror.hinamizawa.ai/v3/osu/beatmaps/s/{setId}", token);
            var set = response.RootElement;
            if (set.Integer("id") != setId || set.Field("availability").Field("download_disabled").ValueKind == JsonValueKind.True ||
                query.Status is not ("" or "all") && set.Text("status") != query.Status) return new([]);
            var maps = Difficulties(set, query, beatmapId);
            return maps.Length == 0 ? new([]) : new([Offer(set, setId, beatmapId, maps, false, query.DifficultyFiltered)]);
        }
    }

    private static async Task<ChartPage> Sayobot(ChartHttp http, ChartQuery query, int setId, int beatmapId, CancellationToken token)
    {
        string lookup = setId > 0 ? $"K={setId}&T=0" : $"K={beatmapId}&T=1";
        using var response = await http.JsonAsync("https://api.sayobot.cn/v2/beatmapinfo?" + lookup, token);
        var set = response.RootElement.Field("data");
        int id = set.Integer("sid");
        if (id <= 0 || setId > 0 && id != setId) return new([]);
        if (StatusId(query.Status) is int status && set.Number("approved") != status) return new([]);
        var maps = set.Field("bid_data").Rows().Where(m => m.Integer("mode") == 3 &&
            ValidKeys(m.Number("CS")) && (beatmapId <= 0 || m.Integer("bid") == beatmapId))
            .Select(m => Difficulty(m, true, set.Number("bpm"))).ToArray();
        if (maps.Length == 0) throw new DownloadException("no_mania");
        maps = Array.FindAll(maps, m => Matches(query, m));
        return maps.Length == 0 ? new([]) : new([Offer(set, id, beatmapId, maps, true, query.DifficultyFiltered)]);
    }

    private static ChartDifficulty Difficulty(JsonElement m, bool sayo, double setBpm)
    {
        string singles = sayo ? "circles" : "count_circles", holds = sayo ? "sliders" : "count_sliders";
        int other = m.Integer(sayo ? "spinners" : "count_spinners");
        return new(m.Integer(sayo ? "CS" : "cs"), Math.Round(m.Number(sayo ? "star" : "difficulty_rating"), 2, MidpointRounding.AwayFromZero),
            m.Integer(sayo ? "bid" : "id"), m.Text("version"), m.Number("bpm") is > 0 and var bpm ? bpm : setBpm,
            m.Integer(sayo ? "length" : "total_length"), Notes: m.Integer(singles) + m.Integer(holds) + other,
            Holds: other == 0 ? m.HoldCount(singles, holds) : null);
    }

    private static ChartOffer Offer(JsonElement set, int id, int beatmap, ChartDifficulty[] maps, bool sayo, bool filtered)
    {
        var page = $"https://osu.ppy.sh/beatmapsets/{id}" + (beatmap > 0 ? $"#mania/{beatmap}" : "");
        return new(ChartFormat.OsuMania, set.Prefer(sayo ? "titleU" : "title_unicode", "title"),
            set.Prefer(sayo ? "artistU" : "artist_unicode", "artist"), set.Text("creator"), "",
            OsuMirrors.ForSet(id), new(page), id, beatmap)
        {
            Difficulties = maps, Filtered = filtered, Thumbnail = Thumbnail(set, id), Status = Status(set, sayo),
            AlternateTitle = set.Text("title"), AlternateArtist = set.Text("artist"),
            Tags = set.Text("tags"), Origin = set.Text("source")
        };
    }

    internal static Uri? Thumbnail(JsonElement set, int id)
    {
        if (set.Field("nsfw").ValueKind == JsonValueKind.True) return null;
        var covers = set.Field("covers");
        foreach (var name in new[] { "card@2x", "card" })
        {
            if (Uri.TryCreate(covers.Text(name), UriKind.Absolute, out var image) &&
                image.Host == "assets.ppy.sh" && image.AbsolutePath == $"/beatmaps/{id}/covers/{name}.jpg" &&
                ChartHttp.Allowed(image)) return image;
        }
        return null;
    }
}
