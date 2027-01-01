using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// A Manbow entry also contains other artists' links, comments and ranking data.
// Read only the author's DownloadAddress cell and never recurse into linked pages.
internal static class BmsEventPage
{
    public static Uri? Entry(int festival, int number) =>
        festival > 0 && number > 0
            ? new($"https://manbow.nothing.sh/event/event.cgi?action=More_def&num={number}&event={festival}")
            : null;

    public static Uri? Parse(string value)
    {
        if (value.Length > 4096 || !Uri.TryCreate(value, UriKind.Absolute, out var url) ||
            url is not { Scheme: "http" or "https", Host: "manbow.nothing.sh", UserInfo.Length: 0,
                IsDefaultPort: true, AbsolutePath: "/event/event.cgi" }) return null;
        var args = HttpUtility.ParseQueryString(url.Query);
        return args["action"] == "More_def" && int.TryParse(args["event"], out int festival) &&
            int.TryParse(args["num"], out int number) ? Entry(festival, number) : null;
    }

    public static async Task<ChartSource[]> Read(ChartHttp http, Uri page, CancellationToken token)
    {
        if (Parse(page.AbsoluteUri) != page) throw new DownloadException("link");
        using var buffer = new MemoryStream();
        await http.ReadAsync(page, buffer, null, token, eventPage: true);
        // The site uses Shift-JIS. HTML markup and percent-encoded URLs are ASCII.
        string html = Encoding.ASCII.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        int label = html.IndexOf(">DownloadAddress<", ignoreCase);
        if (label < 0) return [];
        int end = html.IndexOf("</tr>", label, ignoreCase);
        if (end < 0 || end - label > 32768) return [];
        var anchors = Regex.Matches(html[label..end], """<a\s+href\s*=\s*["']([^"'<>]+)["']""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        return BmsSources.Packages(anchors.Take(32).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)));
    }
}
