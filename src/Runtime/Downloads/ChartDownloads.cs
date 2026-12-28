using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

public sealed record ChartPage(ChartOffer[] Items, int Next = -1)
{
    public bool HideInstalled { get; init; }
    // Optional metadata request for a whole page. The search stays usable if artwork is offline.
    public Uri? CoverIndex { get; init; }
}
public sealed record SavedChart(string Identity, string Title, bool Existing);
public readonly record struct TransferProgress(long Received, long Total, bool Checking = false, string Source = "");
public sealed class DownloadException(string code, bool retryable = false) : Exception(code)
{
    public bool Retryable { get; } = retryable;
    public Uri? BrowserPage { get; init; }

    public static string Code(Exception exception) => exception switch
    {
        DownloadException ex => ex.Message,
        OperationCanceledException => "timeout",
        HttpRequestException => "network",
        UnauthorizedAccessException or IOException => FailureReason.Describe(exception) switch
        {
            "issue.system.permission" => "denied",
            "issue.system.full" => "disk_full",
            "issue.system.locked" => "locked",
            _ => "storage"
        },
        _ => "service"
    };
}

public interface IChartFeed
{
    Task<ChartPage> SearchAsync(ChartQuery query, int offset, CancellationToken token);
    Task<Dictionary<Uri, Uri>> CoversAsync(Uri index, CancellationToken token);
    Task<byte[]> ThumbnailAsync(Uri address, CancellationToken token);
    Task<ChartOffer> ContentsAsync(ChartOffer item, CancellationToken token);
    Task<ChartOffer?> ResolveBmsAsync(ChartOffer item, CancellationToken token);
    Task<ChartSource[]> EventSourcesAsync(Uri page, CancellationToken token);
    Task CopyAsync(Uri address, Stream output, Action<TransferProgress> progress, CancellationToken token);
}

public interface IChartStore
{
    bool Contains(ChartOffer item);
    Task<SavedChart> InstallAsync(ChartOffer item, Func<Stream, Task> write, Action checking, CancellationToken token);
}

public interface IChartBrowser
{
    Task CopyAsync(ChartOffer item, Stream output, CancellationToken token);
}

// Only immutable search results cross back to the view. All HTTP, file access and validation run off the UI thread.
public sealed class ChartDownloads(IChartFeed feed, IChartStore store, IChartBrowser? browser = null)
{
    public const int PackageLimit = 512 << 20;
    private static bool Supported(ChartFormat format) => format is ChartFormat.OsuMania or ChartFormat.Bms
        or ChartFormat.Quaver or ChartFormat.Etterna or ChartFormat.Malody;

    public Task<ChartPage> SearchAsync(ChartFormat format, string text, int offset, CancellationToken token,
        ChartListing listing = ChartListing.Default) =>
        Task.Run(async () =>
        {
            if (text.Length > 2048 || offset < 0 || !Supported(format))
                throw new DownloadException("query");
            var query = ChartQuery.Parse(format, text, listing);
            if (query.Problem.Length > 0) throw new DownloadException(query.Problem);
            var page = await feed.SearchAsync(query, offset, token);
            token.ThrowIfCancellationRequested();
            var items = page.Items.Where(query.MatchesListing).Select(Prepare)
                .Where(item => query.MatchesInstall(item.Installed));
            return page with { Items = items.ToArray(), HideInstalled = query.HideInstalled };
        }, token);

    private ChartOffer Prepare(ChartOffer item)
    {
        // Quaver's official QP endpoint redirects guests to login. A user-supplied QP URL is independent.
        if (browser != null && (item is { Format: ChartFormat.Quaver, SetId: > 0, Page: not null } ||
            item is { Format: ChartFormat.Bms, Page: not null, CanDownload: false, HasChartDigest: true }))
            item = item with { ViaBrowser = true };
        // A work downloaded from a filtered BMS search can have only a page in the general list.
        return item with { Installed = (item.CanDownload || item is { Format: ChartFormat.Bms, Page: not null })
            && store.Contains(item) };
    }

    internal bool BrowserRetry(DownloadJob job) => browser != null && job.Item is
        { Format: ChartFormat.Bms, Page: not null, ViaBrowser: false } &&
        (job.Item.Difficulties.Length == 0 || job.Item.HasChartDigest) &&
        job.Problem is "webpage" or "no_link" or "unavailable" or "archive" or "bms_difference" or "no_bms";

    public Task<byte[]> ThumbnailAsync(Uri address, CancellationToken token) =>
        feed.ThumbnailAsync(address, token);

    public Task<Dictionary<Uri, Uri>> CoversAsync(Uri index, CancellationToken token) =>
        Task.Run(() => feed.CoversAsync(index, token), token);

    public Task<ChartOffer> ContentsAsync(ChartOffer item, CancellationToken token) =>
        Task.Run(async () => Prepare(await feed.ContentsAsync(item, token)), token);

    public async Task<ChartOffer> TrackAsync(ChartOffer pack, int position, CancellationToken token)
    {
        if (!pack.IsOsuPack || (uint)position >= pack.Tracks.Length || pack.Tracks[position].SetId <= 0)
            throw new DownloadException("query");
        var track = pack.Tracks[position];
        var page = await SearchAsync(ChartFormat.OsuMania, $"set={track.SetId}", 0, token).ConfigureAwait(false);
        var item = page.Items.FirstOrDefault(row => row.SetId == track.SetId) ?? throw new DownloadException("no_mania");
        return item with { Thumbnail = item.Thumbnail ?? track.Thumbnail };
    }

    public Task<SavedChart> InstallAsync(ChartOffer item, Action<TransferProgress> progress, CancellationToken token,
        string mirror = "") =>
        Task.Run(() =>
        {
            if (!item.CanDownload || !Supported(item.Format))
                throw new DownloadException("link");
            if (!item.ViaBrowser) return ChartTransfer.InstallAsync(feed, store, item, mirror, progress, token);
            if (browser == null || item.Page == null) throw new DownloadException("link");
            return store.InstallAsync(item, async output =>
            {
                var selected = item.Difficulties.Length == 0 ? await feed.ContentsAsync(item, token) : item;
                await browser.CopyAsync(selected, output, token);
            }, () => progress(new(0, 0, Checking: true)), token);
        }, token);
}
