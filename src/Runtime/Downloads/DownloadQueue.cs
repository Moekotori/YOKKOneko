using System.Diagnostics;

namespace YokkoNeko.Runtime.Downloads;

public sealed record DownloadJob(ChartOffer Item, string Mirror)
{
    public string Key { get; } = Item.PackageKey;
    public string Problem { get; init; } = "";
}

// Owned by the browser's synchronization context. Keep the chosen difficulty and
// mirror with the job. Only one archive is ever being written or validated.
public sealed class DownloadQueue(ChartDownloads downloads)
{
    public const int Capacity = 36; // Room for the 35 separate Celestial sets.
    private readonly List<DownloadJob> pending = [], failed = [];
    private CancellationTokenSource? current;
    public IEnumerable<DownloadJob> Jobs => pending.Concat(failed);
    public bool Canceling => current?.IsCancellationRequested == true;
    public bool BrowserRetry(DownloadJob job) => downloads.BrowserRetry(job);
    public event Action? Changed;
    public event Action<TransferProgress>? Progressed;
    public event Action<DownloadJob, SavedChart>? Saved;

    public bool Enqueue(ChartOffer item, string mirror)
        => EnqueueBatch([item], mirror);

    // Reserve the whole course before starting its first transfer. A queue close
    // to capacity must not leave the player with a silently truncated set.
    public bool EnqueueBatch(ChartOffer[] items, string mirror)
    {
        if (items.Length == 0 || items.Length > Capacity) return false;
        var jobs = Array.ConvertAll(items, item => new DownloadJob(item, mirror));
        var keys = new HashSet<string>();
        if (jobs.Any(job => !job.Item.CanDownload || job.Key.Length == 0 || !keys.Add(job.Key)) ||
            pending.Any(job => keys.Contains(job.Key)) ||
            pending.Count + failed.Count(job => !keys.Contains(job.Key)) + jobs.Length > Capacity) return false;
        failed.RemoveAll(job => keys.Contains(job.Key));
        pending.AddRange(jobs);
        if (current == null) _ = DrainAsync();
        else Changed?.Invoke();
        return true;
    }

    public void Retry(string key, string mirror)
    {
        if (failed.Find(entry => entry.Key == key) is { } job)
            Enqueue(BrowserRetry(job) ? job.Item with { ViaBrowser = true } : job.Item, mirror);
    }

    public void Remove(string key)
    {
        if (current != null && pending[0].Key == key) current.Cancel();
        else
        {
            pending.RemoveAll(entry => entry.Key == key);
            failed.RemoveAll(entry => entry.Key == key);
        }
        Changed?.Invoke();
    }

    public void Clear()
    {
        failed.Clear();
        if (current != null)
        {
            pending.RemoveRange(1, pending.Count - 1);
            current.Cancel();
        }
        else pending.Clear();
        Changed?.Invoke();
    }

    private async Task DrainAsync()
    {
        while (pending.Count > 0)
        {
            using var request = new CancellationTokenSource();
            var job = pending[0];
            current = request;
            Changed?.Invoke();
            IProgress<TransferProgress> progress = new Progress<TransferProgress>(value =>
            {
                if (current == request && !request.IsCancellationRequested) Progressed?.Invoke(value);
            });
            long last = 0;
            SavedChart? result = null;
            try
            {
                result = await downloads.InstallAsync(job.Item, value =>
                {
                    if (value.Received > 0 && value.Received != value.Total && last != 0 &&
                        Stopwatch.GetElapsedTime(last).TotalMilliseconds < 100) return;
                    last = Stopwatch.GetTimestamp();
                    progress.Report(value);
                }, request.Token, job.Mirror);
            }
            catch (Exception ex)
            {
                if (!request.IsCancellationRequested)
                {
                    var item = ex is DownloadException { BrowserPage: { } page }
                        ? job.Item with { BrowserPage = page } : job.Item;
                    failed.Add(job with { Item = item, Problem = DownloadException.Code(ex) });
                }
            }
            if (result != null) Saved?.Invoke(job, result);
            pending.RemoveAt(0);
            current = null;
        }
        Changed?.Invoke();
    }
}
