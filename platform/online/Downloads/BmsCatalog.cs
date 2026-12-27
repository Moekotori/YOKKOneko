using System.Text.Json;
using System.Web;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class BmsCatalog
{
    private const string Api = "https://api.bmssearch.net/v1/bmses/";

    public static bool ValidId(string id) => id.Length is > 0 and <= 128 &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static async Task<ChartPage> Search(ChartHttp http, ChartQuery query, int offset, CancellationToken token)
    {
        string keyword = query.SearchKeyword.Length == 0 ? "" : "&q=" + Uri.EscapeDataString(query.SearchKeyword);
        if (query.DifficultyFiltered || query.NineKeys)
        {
            // Combining numeric bounds in this endpoint can time out. Request the lane and file
            // type, then check all bounds on the same difficulty in BmsPatternPage.
            // The pattern endpoint omits artwork. A single optional work listing can
            // supply recent previews without issuing a separate request for every song.
            var covers = new Uri($"{Api}search?limit=100&offset={offset}{keyword}");
            if (query.NineKeys) keyword += "&laneType=P_9K";
            else if (query.Keys != 0) keyword += $"&laneType=B_{query.Keys}K";
            if (query.Extension.Length != 0) keyword += "&fileExtension=." + query.Extension;
            var page = await SearchPatterns(http, query, offset, keyword, token);
            return page with { CoverIndex = covers };
        }
        using var response = await http.JsonAsync(
            $"{Api}search?limit={ChartFeed.PageSize}&offset={offset}{keyword}", token);
        var rows = response.RootElement;
        var items = rows.Rows().Take(ChartFeed.PageSize).Where(row => ValidId(row.Text("id"))).Select(Offer)
            .OrderBy(item => item.File == null ? 2 : item.File.Host == "drive.google.com" ? 1 : 0).ToArray();
        return new(items, rows.GetArrayLength() < ChartFeed.PageSize ? -1 : offset + ChartFeed.PageSize);
    }

    private static async Task<ChartPage> SearchPatterns(ChartHttp http, ChartQuery query, int offset,
        string filter, CancellationToken token)
    {
        // Multiple difficulty rows can refer to a single work. Bound the extra requests.
        const int batch = 100;
        var page = new BmsPatternPage(query);
        for (int i = 0; i < 3 && page.Count < ChartFeed.PageSize; i++)
        {
            using var patterns = await http.JsonAsync(
                $"https://api.bmssearch.net/v1/patterns/search?limit={batch}&offset={offset}{filter}", token);
            int consumed = page.Append(patterns.RootElement);
            offset += consumed;
            if (consumed < patterns.RootElement.GetArrayLength()) break;
            if (consumed < batch) return page.Finish();
        }
        return page.Finish(offset);
    }

    public static async Task<ChartOffer?> Work(ChartHttp http, string id, CancellationToken token)
    {
        using var response = await http.JsonAsync(Api + id, token);
        var row = response.RootElement;
        return row.Text("id") == id ? Offer(row) : null;
    }

    public static async Task<ChartPage> Lookup(ChartHttp http, ChartQuery query, string id, CancellationToken token)
    {
        var work = await Work(http, id, token);
        if (work == null) return new([]);
        if (!query.DifficultyFiltered && !query.NineKeys) return new([work]);
        return await Patterns(http, work, query, token);
    }

    public static async Task<ChartPage> Patterns(ChartHttp http, ChartOffer work, ChartQuery query, CancellationToken token)
    {
        if (work.Page?.Segments.LastOrDefault() is not { } id || !ValidId(id)) return new([]);
        using var patterns = await http.JsonAsync(Api + id + "/patterns", token);
        var page = new BmsPatternPage(query, work);
        page.Append(patterns.RootElement);
        return page.Finish();
    }

    private static ChartOffer Offer(JsonElement row)
    {
        var addresses = new List<Uri>();
        if (row.Field("downloads") is { ValueKind: JsonValueKind.Array } links)
        {
            foreach (var link in links.Rows())
            {
                if (!Uri.TryCreate(link.Text("url"), UriKind.Absolute, out var url) || !ChartHttp.Allowed(url)) continue;
                if (PackageLink(url) is not { } candidate) continue;
                if (ChartHttp.Allowed(candidate)) addresses.Add(candidate);
            }
        }
        // Keep the author's order within each group. A cloud share may need a web confirmation.
        var sources = addresses.Distinct()
            .OrderBy(u => !u.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .Take(4).Select(u => new ChartSource(u.IdnHost, u)).ToArray();
        return new(ChartFormat.Bms, row.Text("title"), row.Text("artist"), row.Text("genre"),
            sources.FirstOrDefault()?.Name ?? "BMS SEARCH", sources, new Uri("https://bmssearch.net/bmses/" + row.Text("id")))
        {
            Thumbnail = Thumbnail(row)
        };
    }

    public static Dictionary<Uri, Uri> Covers(JsonElement rows)
    {
        Dictionary<Uri, Uri> images = [];
        foreach (var row in rows.Rows().Take(100))
        {
            string id = row.Text("id");
            if (ValidId(id) && Thumbnail(row) is { } image) images[new Uri("https://bmssearch.net/bmses/" + id)] = image;
        }
        return images;
    }

    private static Uri? Thumbnail(JsonElement row)
    {
        if (row.Field("previews") is not { ValueKind: JsonValueKind.Array } previews) return null;
        foreach (var preview in previews.Rows())
        {
            string id = preview.Text("parameter");
            if (preview.Text("service") == "YOUTUBE" && id.Length == 11 && ValidId(id))
                return new Uri($"https://i.ytimg.com/vi/{id}/mqdefault.jpg");
        }
        return null;
    }

    internal static Uri? PackageLink(Uri url)
    {
        if (url.Host is "drive.google.com" or "drive.usercontent.google.com")
        {
            var query = HttpUtility.ParseQueryString(url.Query);
            string? id = url.AbsolutePath.Trim('/').Split('/') is ["file", "d", var key, ..] ? key : query["id"];
            if (id == null || !ValidId(id)) return null;
            string resource = query["resourcekey"] is { } value && ValidId(value) ? "&resourcekey=" + value : "";
            return new Uri($"https://drive.google.com/uc?export=download&id={id}{resource}");
        }
        if (!url.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return null;
        if (url.Host is "www.dropbox.com" or "dropbox.com")
        {
            var query = HttpUtility.ParseQueryString(url.Query);
            query["dl"] = "1";
            return new UriBuilder(url) { Query = query.ToString(), Fragment = "" }.Uri;
        }
        return url;
    }
}
