using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

public static class BmsGradeDownloads
{
    public static Uri? EventPage(BmsCourseSong song) => BmsEventPage.Entry(song.Festival, song.Entry);

    public static Uri PatternPage(BmsCourseSong song)
    {
        string sha = song.Hash.Length == 64 ? song.Hash : song.Sha256;
        return new Uri("https://bmssearch.net/" + (sha.Length == 64 && sha.All(Uri.IsHexDigit)
            ? "patterns/" + sha.ToLowerInvariant() : "search/patterns?q=" + Uri.EscapeDataString(song.Title)));
    }

    public static ChartOffer Offer(BmsCourseSong song, int keys)
    {
        string digest = song.Hash.ToLowerInvariant();
        if (digest.Length is not (32 or 64) || !digest.All(Uri.IsHexDigit)) throw new DownloadException("link");
        bool known = BmsCatalog.ValidId(song.Work);
        string sha = digest.Length == 64 ? digest : song.Sha256;
        var page = known ? new Uri("https://bmssearch.net/bmses/" + song.Work) : PatternPage(song);
        return new(ChartFormat.Bms, song.Title, song.Artist, "", "BMS SEARCH", [], page)
        {
            BmsEvent = song.Difference ? null : EventPage(song),
            Filtered = true, RequireAllDifficulties = true,
            PendingBmsId = known && !song.Difference ? song.Work : null,
            PendingBmsHash = known || song.Difference ? null : digest,
            Difficulties = [new(keys, song.Level, 0, "", Sha256: sha, Md5: digest.Length == 32 ? digest : "")]
        };
    }

    // A difficulty table can refer to an independently distributed sabun.
    // Installing the original work by itself would leave that slot unplayable.
    internal static async Task<ChartOffer?> Resolve(ChartHttp http, string hash, CancellationToken token)
    {
        if (hash.Length is not (32 or 64) || !hash.All(Uri.IsHexDigit)) throw new DownloadException("link");
        using var doc = await http.JsonAsync("https://api.bmssearch.net/v1/patterns/" + hash, token);
        var row = doc.RootElement;
        string actual = row.Field("file").Text(hash.Length == 32 ? "hashMd5" : "hashSha256");
        if (!hash.Equals(actual, StringComparison.OrdinalIgnoreCase)) throw new DownloadException("no_bms");
        if (row.Text("packType") != "INCLUDED") throw new DownloadException("bms_difference");
        string id = row.Field("bms").Text("id");
        if (!BmsCatalog.ValidId(id)) throw new DownloadException("no_link");
        return await BmsCatalog.Work(http, id, token);
    }
}
