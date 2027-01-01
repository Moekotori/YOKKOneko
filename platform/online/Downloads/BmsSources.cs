using System.Web;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class BmsSources
{
    // Untrusted catalog links never cause an HTTP request over cleartext.
    public static ChartSource[] Packages(IEnumerable<string> links)
    {
        return links.Select(Candidate).OfType<Uri>().Where(ChartHttp.Allowed).Distinct()
            .OrderBy(u => !u.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .Take(4).Select(u => new ChartSource(u.IdnHost, u)).ToArray();
    }

    private static Uri? Candidate(string link)
    {
        if (link.Length > 4096 || !Uri.TryCreate(link, UriKind.Absolute, out var url)) return null;
        if (url is { Scheme: "http", IsDefaultPort: true, UserInfo.Length: 0 } &&
            !Uri.TryCreate("https://" + url.Authority + url.PathAndQuery, UriKind.Absolute, out url)) return null;
        if (!ChartHttp.Allowed(url)) return null;
        // The retired Dropbox Public folder has a path-preserving BMS archive.
        // Only map public numeric accounts. Never forward share keys or signed queries.
        if (url.Host is "dl.dropbox.com" or "dl.dropboxusercontent.com" &&
            url.AbsolutePath.Split('/') is ["", "u", { Length: > 0 } user, _, ..] &&
            user.All(char.IsAsciiDigit) && url.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return new Uri("https://dropbox.bms.ms" + url.AbsolutePath);
        return PackageLink(url);
    }

    internal static Uri? PackageLink(Uri url)
    {
        if (url.Host is "drive.google.com" or "drive.usercontent.google.com" ||
            url.Host == "docs.google.com" && url.AbsolutePath == "/uc")
        {
            var query = HttpUtility.ParseQueryString(url.Query);
            string? id = url.AbsolutePath.Trim('/').Split('/') is ["file", "d", var key, ..] ? key : query["id"];
            if (id == null || !BmsCatalog.ValidId(id)) return null;
            string resource = query["resourcekey"] is { } value && BmsCatalog.ValidId(value) ? "&resourcekey=" + value : "";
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
