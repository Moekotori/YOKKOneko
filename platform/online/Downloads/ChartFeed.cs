using System.Globalization;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

public sealed class ChartFeed(HttpMessageHandler? handler = null) : IChartFeed, IDisposable
{
    internal const int PageSize = 12;
    private readonly ChartHttp http = new(handler);

    public async Task CopyAsync(ChartOffer item, Stream output, Action<TransferProgress> progress, CancellationToken token)
    {
        var address = item.File;
        if (address == null && item.PendingBmsId is { } id && BmsCatalog.ValidId(id))
            address = (await BmsCatalog.Work(http, id, token))?.File;
        await http.ReadAsync(address ?? throw new DownloadException("no_link"), output, progress, token);
    }

    public Task<ChartPage> SearchAsync(ChartQuery query, int offset, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var format = query.Format;
        string text = query.Text;
        if (text.StartsWith("osu.ppy.sh/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("old.ppy.sh/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("bmssearch.net/", StringComparison.OrdinalIgnoreCase))
            text = "https://" + text;
        if (Uri.TryCreate(text, UriKind.Absolute, out var url))
        {
            if (url.Scheme is not ("https" or "http") || url.UserInfo.Length != 0)
                throw new DownloadException("link");
            var parts = url.AbsolutePath.Trim('/').Split('/');
            if (url.Host is "osu.ppy.sh" or "old.ppy.sh")
            {
                if (query.Filtered && format != ChartFormat.OsuMania) throw new DownloadException("direct_filter");
                if (parts.Length >= 2 && Positive(parts[1]) is int id)
                {
                    if (parts[0] is "b" or "beatmaps") return OsuCatalog.Lookup(http, query, 0, id, token);
                    if (parts[0] is "beatmapsets" or "s" or "d")
                    {
                        int beatmap = url.Fragment.Split('/') is ["#mania", var child] ? Positive(child) ?? 0 : 0;
                        return OsuCatalog.Lookup(http, query, id, beatmap, token);
                    }
                }
                throw new DownloadException("link");
            }
            if (url.Host is "bmssearch.net" or "www.bmssearch.net")
            {
                if (query.Filtered && format != ChartFormat.Bms) throw new DownloadException("direct_filter");
                if (parts is ["bmses", var id] && BmsCatalog.ValidId(id)) return BmsCatalog.Lookup(http, query, id, token);
                throw new DownloadException("link");
            }

            // A pasted URL never goes to the keyword service, even when the extension is unknown.
            if (!ChartHttp.Allowed(url)) throw new DownloadException("link");
            if (query.Filtered) throw new DownloadException("direct_filter");
            format = Path.GetExtension(url.AbsolutePath).ToLowerInvariant() switch
            {
                ".osz" => ChartFormat.OsuMania,
                ".zip" => ChartFormat.Bms,
                ".rar" or ".7z" or ".lzh" => throw new DownloadException("archive"),
                _ => format
            };
            var address = BmsCatalog.PackageLink(url) ?? url;
            string name = Uri.UnescapeDataString(url.Segments[^1]).Trim('/');
            if (name.Length == 0 || !Path.HasExtension(name)) name = url.IdnHost;
            return Task.FromResult(new ChartPage([new(format, name, url.IdnHost, "",
                format == ChartFormat.Bms ? "BMS · ZIP" : "osu! · OSZ", address, null)]));
        }

        if (text.Contains("://") || text.StartsWith("//")) throw new DownloadException("link");
        if (format == ChartFormat.Bms) return BmsCatalog.Search(http, query, offset, token);
        if (text.StartsWith("id=", StringComparison.OrdinalIgnoreCase) && Positive(text[3..]) is int bid)
            return OsuCatalog.Lookup(http, query, 0, bid, token);
        if (Positive(text.StartsWith("set=", StringComparison.OrdinalIgnoreCase) ? text[4..] : text) is int sid)
            return OsuCatalog.Lookup(http, query, sid, 0, token);
        return OsuCatalog.Search(http, query, offset, token);
    }

    private static int? Positive(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0 ? id : null;

    public void Dispose() => http.Dispose();
}

internal static class CatalogJson
{
    public static JsonElement Field(this JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var prop) ? prop : default;
    public static string Text(this JsonElement value, string key) =>
        value.Field(key) is { ValueKind: JsonValueKind.String } field ? field.GetString()!.Trim() : "";
    public static string Prefer(this JsonElement value, string translated, string fallback) =>
        value.Text(translated) is { Length: > 0 } text ? text : value.Text(fallback);
    public static double Number(this JsonElement value, string key) =>
        value.Field(key) is { ValueKind: JsonValueKind.Number } field && field.TryGetDouble(out double d)
            && double.IsFinite(d) ? d : 0;
    public static int Integer(this JsonElement value, string key) => (int)value.Number(key);
    public static JsonElement.ArrayEnumerator Rows(this JsonElement array) => array.ValueKind == JsonValueKind.Array
        ? array.EnumerateArray() : throw new DownloadException("service");
}
