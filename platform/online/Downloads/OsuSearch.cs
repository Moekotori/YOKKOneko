using System.Globalization;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal sealed class OsuSearch(ChartHttp http)
{
    // Keep the working directory for this feed. Its row offsets depend on its own result order.
    private volatile bool preferHinai;

    public async Task<ChartPage> Search(ChartQuery query, int offset, CancellationToken token)
    {
        bool hinai = preferHinai;
        try { return await Page(query, offset, hinai, token); }
        catch (Exception ex) when (offset == 0 && !token.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or DownloadException { Message: "service" or "busy" })
        {
            var page = await Page(query, offset, !hinai, token);
            token.ThrowIfCancellationRequested();
            preferHinai = !hinai;
            return page;
        }
    }

    private async Task<ChartPage> Page(ChartQuery query, int offset, bool hinai, CancellationToken token)
    {
        int batch = ChartFeed.PageSize + (query.DifficultyFiltered ? 16 : 8);
        string url = hinai ? $"https://mirror.hinamizawa.ai/api/v2/search?mode=3&amount={batch}"
            : $"https://catboy.best/api/v2/search?mode=3&limit={batch}";
        string filter = OsuCatalog.StatusId(query.ListingStatus) is int status ? $"&status={status}" : "";
        // hinai applies bracket filters after pagination, so a short filtered batch would hide later pages.
        string keyword = hinai ? query.SearchKeyword : MinoKeyword(query);
        if (keyword.Length > 0) filter += "&q=" + Uri.EscapeDataString(keyword);

        int batches = hinai && query.DifficultyFiltered || query.Tempo.Active || query.Length.Active ||
            query.Notes.Active || query.Fields.Count > 0 || query.LongNotePercent.Active ? 3 : 1;
        var items = new List<ChartOffer>();
        for (int request = 0; request < batches; request++)
        {
            using var response = await http.JsonAsync($"{url}&offset={offset}{filter}", token);
            var sets = response.RootElement;
            int consumed = 0;
            foreach (var set in sets.Rows().Take(batch))
            {
                consumed++;
                if (OsuCatalog.Listing(set, query) is not { } offer) continue;
                items.Add(offer);
                if (items.Count == ChartFeed.PageSize) break;
            }
            offset += consumed;
            if (consumed == sets.GetArrayLength() && consumed < batch) return new(items.ToArray());
            if (items.Count == ChartFeed.PageSize) break;
        }
        return new(items.ToArray(), offset);
    }

    private static string MinoKeyword(ChartQuery query)
    {
        // Mino uses strict comparisons. Verify the displayed rating on the same difficulty locally.
        var terms = new List<string>();
        if (query.SearchKeyword.Length != 0) terms.Add(query.SearchKeyword);
        if (query.Keys != 0) terms.Add($"cs={query.Keys}");
        string Number(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        if (query.Minimum is > 0 and double min) terms.Add("stars>" + Number(min - .01));
        if (query.Maximum is double max) terms.Add("stars<" + Number(max + .01));
        return string.Join(' ', terms);
    }
}
