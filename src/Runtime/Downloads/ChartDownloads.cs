using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

public sealed record ChartPage(ChartOffer[] Items, int Next = -1);
public sealed record SavedChart(string Identity, string Title, bool Existing);
public readonly record struct TransferProgress(long Received, long Total, bool Checking = false, string Source = "");
public sealed class DownloadException(string code, bool retryable = false) : Exception(code)
{
    public bool Retryable { get; } = retryable;
}

public interface IChartFeed
{
    Task<ChartPage> SearchAsync(ChartQuery query, int offset, CancellationToken token);
    Task<byte[]> ThumbnailAsync(Uri address, CancellationToken token);
    Task<ChartOffer> ContentsAsync(ChartOffer item, CancellationToken token);
    Task<ChartSource[]> ResolveAsync(string id, CancellationToken token);
    Task CopyAsync(Uri address, Stream output, Action<TransferProgress> progress, CancellationToken token);
}

public interface IChartStore
{
    bool Contains(ChartOffer item);
    Task<SavedChart> InstallAsync(ChartOffer item, Func<Stream, Task> write, Action checking, CancellationToken token);
}

// Only immutable search results cross back to the view. All HTTP, file access and validation run off the UI thread.
public sealed class ChartDownloads(IChartFeed feed, IChartStore store)
{
    private static bool Supported(ChartFormat format) => format is ChartFormat.OsuMania or ChartFormat.Bms
        or ChartFormat.Quaver or ChartFormat.Etterna or ChartFormat.Malody;

    public Task<ChartPage> SearchAsync(ChartFormat format, string text, int offset, CancellationToken token,
        bool osuPacks = false) =>
        Task.Run(async () =>
        {
            if (text.Length > 2048 || offset < 0 || !Supported(format) || osuPacks && format != ChartFormat.OsuMania)
                throw new DownloadException("query");
            var query = ChartQuery.Parse(format, text, osuPacks);
            if (query.Problem.Length > 0) throw new DownloadException(query.Problem);
            var page = await feed.SearchAsync(query, offset, token);
            token.ThrowIfCancellationRequested();
            var items = page.Items.Select(item => item with { Installed = item.CanDownload && store.Contains(item) });
            if (query.HideInstalled) items = items.Where(item => !item.Installed);
            return page with { Items = items.ToArray() };
        }, token);

    public Task<byte[]> ThumbnailAsync(Uri address, CancellationToken token) =>
        feed.ThumbnailAsync(address, token);

    public Task<ChartOffer> ContentsAsync(ChartOffer item, CancellationToken token) =>
        Task.Run(() => feed.ContentsAsync(item, token), token);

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
            return ChartTransfer.InstallAsync(feed, store, item, mirror, progress, token);
        }, token);
}
