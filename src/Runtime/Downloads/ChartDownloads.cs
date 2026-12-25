using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// Filtered BMS hits carry a work ID. Resolve the author's URL on demand. Never download Page as an archive.
public sealed record ChartOffer(ChartFormat Format, string Title, string Artist, string Credit, string Detail,
    Uri? File, Uri? Page, int SetId = 0, int BeatmapId = 0)
{
    public bool Installed { get; init; }
    public string? PendingBmsId { get; init; }
    public bool CanDownload => File != null || PendingBmsId != null;
    public ChartDifficulty[] Difficulties { get; init; } = [];
    public bool Filtered { get; init; }
    public ChartOffer SelectDifficulty(int index) => index == -1 ? this :
        (uint)index < Difficulties.Length ? this with { Difficulties = [Difficulties[index]], Filtered = true } :
        throw new DownloadException("query");
    public string KeyLabel => string.Join(" / ", Difficulties.Select(d => d.Keys).Distinct().Order().Select(k => $"{k}K"));
    public string RatingLabel
    {
        get
        {
            var ratings = Difficulties.Where(d => d.Rating > 0).Select(d => d.Rating).ToArray();
            if (ratings.Length == 0) return "";
            bool bms = Format == ChartFormat.Bms;
            string Number(double n) => n.ToString(bms ? "0.##" : "0.00", CultureInfo.InvariantCulture);
            double low = ratings.Min(), high = ratings.Max();
            return (bms ? "Lv. " : "★ ") + Number(low) + (low == high ? "" : "–" + Number(high));
        }
    }
    public string Summary => Difficulties.Length == 0 ? Detail : (KeyLabel + "   " + RatingLabel).TrimEnd();
}

public readonly record struct ChartDifficulty(int Keys, double Rating, int Id, string Name,
    double Bpm = 0, int Seconds = 0, bool VariableBpm = false);
public sealed record ChartPage(ChartOffer[] Items, int Next = -1);
public sealed record SavedChart(string Identity, string Title, bool Existing);
public readonly record struct TransferProgress(long Received, long Total, bool Checking = false);
public sealed class DownloadException(string code) : Exception(code);

public interface IChartFeed
{
    Task<ChartPage> SearchAsync(ChartQuery query, int offset, CancellationToken token);
    Task CopyAsync(ChartOffer item, Stream output, Action<TransferProgress> progress, CancellationToken token);
}

public interface IChartStore
{
    bool Contains(ChartOffer item);
    Task<SavedChart> InstallAsync(ChartOffer item, Func<Stream, Task> write, Action checking, CancellationToken token);
}

// Only immutable search results cross back to the view. All HTTP, file access and validation run off the UI thread.
public sealed class ChartDownloads(IChartFeed feed, IChartStore store)
{
    public Task<ChartPage> SearchAsync(ChartFormat format, string text, int offset, CancellationToken token) =>
        Task.Run(async () =>
        {
            if (text.Length > 2048 || offset < 0 || format is not (ChartFormat.OsuMania or ChartFormat.Bms))
                throw new DownloadException("query");
            var query = ChartQuery.Parse(format, text);
            if (query.Problem.Length > 0) throw new DownloadException(query.Problem);
            var page = await feed.SearchAsync(query, offset, token);
            token.ThrowIfCancellationRequested();
            return page with { Items = Array.ConvertAll(page.Items,
                item => item with { Installed = item.CanDownload && store.Contains(item) }) };
        }, token);

    public Task<SavedChart> InstallAsync(ChartOffer item, Action<TransferProgress> progress, CancellationToken token) =>
        Task.Run(() =>
        {
            if (!item.CanDownload || item.Format is not (ChartFormat.OsuMania or ChartFormat.Bms))
                throw new DownloadException("link");
            return store.InstallAsync(item, output => feed.CopyAsync(item, output, progress, token),
                () => progress(new(0, 0, Checking: true)), token);
        }, token);
}
