using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

public sealed class ChartFeed : IChartFeed, IDisposable
{
    internal const int PageSize = 32;
    private readonly ChartHttp http;
    private readonly OsuSearch osu;
    private readonly OsuPackCatalog packs;
    private readonly StepManiaCatalog stepMania;

    public ChartFeed(HttpMessageHandler? handler = null)
    {
        http = new(handler);
        osu = new(http);
        packs = new(http);
        stepMania = new(http);
    }

    public async Task<ChartOffer> ContentsAsync(ChartOffer item, CancellationToken token)
    {
        if (item.Tracks.Length == 0 && item.PackTag is { Length: > 0 } tag)
            return item with { Tracks = await packs.Contents(tag, token) };
        if (item.Format == ChartFormat.Bms && item.Difficulties.Length == 0 && item.Page != null)
        {
            var page = await BmsCatalog.Patterns(http, item, new(ChartFormat.Bms, ""), token);
            // A list shortcut still requests the whole work. Only an explicit selection filters the import.
            if (page.Items.Length == 1) return item with { Difficulties = page.Items[0].Difficulties };
        }
        return item;
    }

    public async Task<Dictionary<Uri, Uri>> CoversAsync(Uri index, CancellationToken token)
    {
        using var json = await http.JsonAsync(index.AbsoluteUri, token);
        return index.Host switch
        {
            "stepmaniaonline.net" => StepManiaBanners.Read(json.RootElement),
            "api.bmssearch.net" => BmsCatalog.Covers(json.RootElement),
            _ => []
        };
    }

    public async Task<byte[]> ThumbnailAsync(Uri address, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await http.ReadAsync(address, buffer, null, token).ConfigureAwait(false);
        return buffer.ToArray();
    }

    public Task<ChartOffer?> ResolveBmsAsync(ChartOffer item, CancellationToken token)
    {
        if (item.PendingBmsId is { } id && BmsCatalog.ValidId(id))
            return BmsCatalog.Work(http, id, token);
        if (item.PendingBmsHash is { } hash)
            return BmsGradeDownloads.Resolve(http, hash, token);
        throw new DownloadException("link");
    }

    public Task<ChartSource[]> EventSourcesAsync(Uri page, CancellationToken token) =>
        BmsEventPage.Read(http, page, token);

    public async Task CopyAsync(Uri address, Stream output, Action<TransferProgress> progress, CancellationToken token)
    {
        try { await http.ReadAsync(address, output, progress, token); }
        catch (DownloadException e) when (address is { Host: "drive.google.com", AbsolutePath: "/uc" } &&
            e.Message is "webpage" or "unavailable" or "archive")
        {
            // Confirmation stays in the user's browser. Do not replay form tokens or cookies.
            throw new DownloadException(e.Message, e.Retryable) { BrowserPage = address };
        }
    }

    public Task<ChartPage> SearchAsync(ChartQuery query, int offset, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (ChartLinks.Parse(http, packs, stepMania, query, token) is { } link) return link;
        if (query.Listing == ChartListing.StepMania) return stepMania.Search(query, offset, token);
        string text = query.Text;
        if (query.OsuPacks || query.Format == ChartFormat.OsuMania &&
            (OsuPackCatalog.Tag(text) != null || text.StartsWith("pack=", StringComparison.OrdinalIgnoreCase)))
            return packs.Search(query, offset, token);
        switch (query.Format)
        {
            case ChartFormat.Bms:
                return BmsCatalog.Search(http, query, offset, token);
            case ChartFormat.Etterna:
                return ChartLinks.Positive(text) is int pack
                    ? EtternaCatalog.Lookup(http, query, pack, token)
                    : EtternaCatalog.Search(http, query, offset, token);
            case ChartFormat.Malody:
                throw new DownloadException("malody_link");
        }
        bool quaver = query.Format == ChartFormat.Quaver;
        if (text.StartsWith("id=", StringComparison.OrdinalIgnoreCase) && ChartLinks.Positive(text[3..]) is int bid)
            return quaver ? QuaverCatalog.Lookup(http, query, 0, bid, token) : OsuCatalog.Lookup(http, query, 0, bid, token);
        if (ChartLinks.Positive(text.StartsWith("set=", StringComparison.OrdinalIgnoreCase) ? text[4..] : text) is int sid)
            return quaver ? QuaverCatalog.Lookup(http, query, sid, 0, token) : OsuCatalog.Lookup(http, query, sid, 0, token);
        return quaver ? QuaverCatalog.Search(http, query, offset, token) : osu.Search(query, offset, token);
    }

    public void Dispose() => http.Dispose();
}
