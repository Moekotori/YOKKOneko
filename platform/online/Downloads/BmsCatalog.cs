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
        string keyword = query.Text.Length == 0 ? "" : "&q=" + Uri.EscapeDataString(query.Text);
        if (query.Filtered)
        {
            string lane = query.Keys == 0 ? "" : $"&laneType=B_{query.Keys}K";
            const int batch = 96;
            using var patterns = await http.JsonAsync(
                $"https://api.bmssearch.net/v1/patterns/search?limit={batch}&offset={offset}{keyword}{lane}", token);
            return Patterns(patterns.RootElement, query, offset, batch);
        }
        using var response = await http.JsonAsync(
            $"{Api}search?limit={ChartFeed.PageSize}&offset={offset}{keyword}", token);
        var rows = response.RootElement;
        var items = rows.Rows().Take(ChartFeed.PageSize).Where(row => ValidId(row.Text("id"))).Select(Offer)
            .OrderBy(item => item.File == null ? 2 : item.File.Host == "drive.google.com" ? 1 : 0).ToArray();
        return new(items, rows.GetArrayLength() < ChartFeed.PageSize ? -1 : offset + ChartFeed.PageSize);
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
        if (!query.Filtered) return new([work]);
        using var patterns = await http.JsonAsync(Api + id + "/patterns", token);
        return Patterns(patterns.RootElement, query, 0, int.MaxValue, work);
    }

    // Pattern searches include per-chart levels and a parent ID, but no download links. Group
    // the hits by work and resolve that one URL only when the player presses Download.
    private static ChartPage Patterns(JsonElement rows, ChartQuery query, int offset, int batch, ChartOffer? work = null)
    {
        var groups = new Dictionary<string, (ChartOffer Offer, List<ChartDifficulty> Maps)>();
        int consumed = 0;
        foreach (var row in rows.Rows().Take(batch))
        {
            var parent = row.Field("bms");
            string id = parent.Text("id");
            int keys = row.Text("laneType") switch { "B_5K" => 5, "B_7K" => 7, _ => 0 };
            double level = row.Number("playlevel");
            var file = row.Field("file");
            if (ValidId(id) && keys != 0 && query.Matches(keys, level) && row.Text("packType") == "INCLUDED" &&
                file.Text("extension").ToLowerInvariant() is ".bms" or ".bme" or ".bml" &&
                (work == null || work.Page?.Segments[^1] == id))
            {
                if (!groups.TryGetValue(id, out var group))
                {
                    if (groups.Count == ChartFeed.PageSize) break;
                    group = (work ?? new ChartOffer(ChartFormat.Bms, parent.Text("title"), row.Text("artist"),
                        row.Text("genre"), "", null, new Uri("https://bmssearch.net/bmses/" + id)) { PendingBmsId = id }, []);
                    groups.Add(id, group);
                }
                var bpm = row.Field("bpm");
                double low = bpm.Number("min"), high = bpm.Number("max");
                group.Maps.Add(new(keys, level, 0, file.Text("name"), high, VariableBpm: low > 0 && low != high));
            }
            consumed++;
        }
        var items = groups.Values.Select(g => g.Offer with { Difficulties = g.Maps.ToArray(), Filtered = true });
        bool more = consumed < rows.GetArrayLength() || consumed == batch;
        return new(items.ToArray(), more ? offset + consumed : -1);
    }

    private static ChartOffer Offer(JsonElement row)
    {
        Uri? file = null;
        if (row.Field("downloads") is { ValueKind: JsonValueKind.Array } links)
        {
            foreach (var link in links.Rows())
            {
                if (!Uri.TryCreate(link.Text("url"), UriKind.Absolute, out var url) || !ChartHttp.Allowed(url)) continue;
                if (PackageLink(url) is not { } candidate) continue;
                file ??= candidate;
                // Prefer a plain ZIP to a cloud share that might still require a web confirmation.
                if (candidate.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    file = candidate;
                    break;
                }
            }
        }
        return new(ChartFormat.Bms, row.Text("title"), row.Text("artist"), row.Text("genre"),
            file?.IdnHost ?? "BMS SEARCH", file, new Uri("https://bmssearch.net/bmses/" + row.Text("id")));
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
