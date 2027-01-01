using System.Globalization;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// The directory reports pack averages, not the difficulty or lane count of individual songs.
internal static class EtternaCatalog
{
    private const string Api = "https://api.etternaonline.com/api/packs";

    public static async Task<ChartPage> Search(ChartHttp http, ChartQuery query, int offset, CancellationToken token)
    {
        string url = $"{Api}?limit={ChartFeed.PageSize}&page={offset + 1}";
        if (query.SearchKeyword.Length > 0) url += "&filter%5Bsearch%5D=" + Uri.EscapeDataString(query.SearchKeyword);
        using var response = await http.JsonAsync(url, token);
        var root = response.RootElement;
        var items = root.Field("data").Rows().Take(ChartFeed.PageSize).Select(row => Offer(row, query))
            .OfType<ChartOffer>().ToArray();
        return new(items, offset + 1 < root.Field("meta").Integer("last_page") ? offset + 1 : -1);
    }

    public static async Task<ChartPage> Lookup(ChartHttp http, ChartQuery query, int id, CancellationToken token)
    {
        using var response = await http.JsonAsync($"{Api}/{id}", token);
        var row = response.RootElement.Field("data");
        return row.Integer("id") == id && Offer(row, query) is { } item ? new([item]) : new([]);
    }

    private static ChartOffer? Offer(JsonElement row, ChartQuery query)
    {
        int id = row.Integer("id");
        if (id <= 0 || row.Field("contains_nsfw").ValueKind == JsonValueKind.True) return null;
        if (!double.TryParse(row.Text("overall"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rating))
            rating = row.Number("overall");
        rating = Math.Round(rating, 2, MidpointRounding.AwayFromZero);
        if (!new ChartRange(query.Minimum, query.Maximum).Matches(rating)) return null;
        string size = row.Text("size");
        string detail = rating > 0 ? "MSD " + rating.ToString("0.00", CultureInfo.InvariantCulture) : "";
        if (size != "") detail += (detail.Length > 0 ? "   ·   " : "") + size;
        List<ChartSource> sources = [];
        foreach (string key in new[] { "download", "mirror" })
        {
            if (!Uri.TryCreate(row.Text(key), UriKind.Absolute, out var url) || !ChartHttp.Allowed(url) ||
                Path.GetExtension(url.AbsolutePath).ToLowerInvariant() is not (".zip" or ".smzip") ||
                sources.Any(s => s.Address == url)) continue;
            sources.Add(new(url.IdnHost, url));
        }
        bool tooBig = size.Split(' ') is [var number, var unit] &&
            double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) &&
            amount * (unit switch { "GB" => 1024, "MB" => 1, _ => 0 }) > ChartHttp.PackageLimit / (1 << 20);
        var banner = Uri.TryCreate(row.Text("banner_path"), UriKind.Absolute, out var image) &&
            image.Host == "storage.etternaonline.com" && ChartHttp.Allowed(image) ? image : null;
        return new(ChartFormat.Etterna, row.Text("name"), "Etterna", detail, detail,
            tooBig ? [] : sources.ToArray(), new Uri($"https://etternaonline.com/packs/{id}"))
        {
            SongCount = row.Integer("song_count"), Thumbnail = banner, Oversized = tooBig
        };
    }
}
