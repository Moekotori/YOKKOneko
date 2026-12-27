using System.Globalization;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class ChartLinks
{
    public static Task<ChartPage>? Parse(ChartHttp http, OsuPackCatalog packs, StepManiaCatalog stepMania,
        ChartQuery query, CancellationToken token)
    {
        var format = query.Format;
        string text = query.Text;
        if (text.StartsWith("osu.ppy.sh/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("old.ppy.sh/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("packs.ppy.sh/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("bmssearch.net/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("quavergame.com/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("stepmaniaonline.net/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("www.stepmaniaonline.net/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("etternaonline.com/", StringComparison.OrdinalIgnoreCase))
            text = "https://" + text;
        if (Uri.TryCreate(text, UriKind.Absolute, out var url))
        {
            if (url.Scheme is not ("https" or "http") || url.UserInfo.Length != 0)
                throw new DownloadException("link");
            var parts = url.AbsolutePath.Trim('/').Split('/');
            if (url.Host is "osu.ppy.sh" or "old.ppy.sh")
            {
                if (query.Filtered && format != ChartFormat.OsuMania) throw new DownloadException("direct_filter");
                if (parts is ["beatmaps", "packs", var packTag])
                    return packs.Lookup(OsuPackCatalog.Tag(packTag) ?? throw new DownloadException("pack_tag"), query, token);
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

            if (url.Host is "quavergame.com" or "www.quavergame.com")
            {
                if (query.Filtered && format != ChartFormat.Quaver) throw new DownloadException("direct_filter");
                if (parts is ["maps", var map] && Positive(map) is int mapId)
                    return QuaverCatalog.Lookup(http, query, 0, mapId, token);
                if (parts is ["download", "mapset", var download] && Positive(download) is int downloadId)
                    return QuaverCatalog.Lookup(http, query, downloadId, 0, token);
                if (parts is ["mapsets", var set] && Positive(set) is int setId)
                    return QuaverCatalog.Lookup(http, query, setId, 0, token);
                if (parts is ["mapsets", var parent, "maps", var child] &&
                    Positive(parent) is int sid && Positive(child) is int bid)
                    return QuaverCatalog.Lookup(http, query, sid, bid, token);
                throw new DownloadException("link");
            }
            if (url.Host is "stepmaniaonline.net" or "www.stepmaniaonline.net")
            {
                if (query.Filtered && query.Listing != ChartListing.StepMania) throw new DownloadException("direct_filter");
                if ((parts is ["pack", _] or ["download", "pack" or "mirror", _]) && Positive(parts[^1]) is int id)
                    return stepMania.Search(query, 0, token, id);
                throw new DownloadException("link");
            }
            if (url.Host is "etternaonline.com" or "www.etternaonline.com")
            {
                if (query.Filtered && (format != ChartFormat.Etterna || query.Listing == ChartListing.StepMania))
                    throw new DownloadException("direct_filter");
                if (parts is ["packs", var pack] && Positive(pack) is int packId)
                    return EtternaCatalog.Lookup(http, query, packId, token);
                throw new DownloadException("link");
            }

            // A pasted URL never goes to the keyword service, even when the extension is unknown.
            if (!ChartHttp.Allowed(url)) throw new DownloadException("link");
            if (query.Filtered) throw new DownloadException("direct_filter");
            string extension = Path.GetExtension(url.AbsolutePath).ToLowerInvariant();
            bool packZip = query.OsuPacks && extension is "" or ".zip" ||
                extension == ".zip" && url.Host == "packs.ppy.sh";
            format = extension switch
            {
                ".osz" => ChartFormat.OsuMania,
                ".qp" => ChartFormat.Quaver,
                ".mcz" => ChartFormat.Malody,
                ".smzip" => ChartFormat.Etterna,
                ".zip" when packZip => ChartFormat.OsuMania,
                ".zip" when format is ChartFormat.Quaver or ChartFormat.Malody or ChartFormat.Etterna => format,
                ".zip" => ChartFormat.Bms,
                ".rar" or ".7z" or ".lzh" => throw new DownloadException("archive"),
                _ => format
            };
            var address = BmsCatalog.PackageLink(url) ?? url;
            string name = Uri.UnescapeDataString(url.Segments[^1]).Trim('/');
            if (name.Length == 0 || !Path.HasExtension(name)) name = url.IdnHost;
            var listing = format == query.Format && !query.OsuPacks ? query.Listing : ChartListing.Default;
            string description = format switch
            {
                ChartFormat.Bms when listing == ChartListing.Pms => "PMS 9K · ZIP",
                ChartFormat.Etterna when listing == ChartListing.StepMania => "StepMania · ZIP",
                ChartFormat.Quaver => "Quaver · QP", ChartFormat.Malody => "Malody Key · MCZ",
                ChartFormat.Etterna => "Etterna / StepMania", ChartFormat.Bms => "BMS · ZIP",
                _ => packZip ? "osu!mania · ZIP" : "osu! · OSZ"
            };
            return Task.FromResult(new ChartPage([new(format, name, url.IdnHost, "", description,
                [new(address.IdnHost, address)], null) { PackTag = packZip ? "" : null, Listing = listing }]));
        }

        if (text.Contains("://") || text.StartsWith("//")) throw new DownloadException("link");
        return null;
    }

    internal static int? Positive(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0 ? id : null;
}
