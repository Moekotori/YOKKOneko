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
    public const int Capacity = 32;
    private readonly List<DownloadJob> pending = [], failed = [];
    private CancellationTokenSource? current;
    public IEnumerable<DownloadJob> Jobs => pending.Concat(failed);
    public bool Canceling => current?.IsCancellationRequested == true;
    public bool BrowserRetry(DownloadJob job) => downloads.BrowserRetry(job);
    public event Action? Changed;
    public event Action<TransferProgress>? Progressed;
    public event Action<DownloadJob, SavedChart>? Saved;

    public bool Enqueue(ChartOffer item, string mirror)
    {
        var job = new DownloadJob(item, mirror);
        if (!item.CanDownload || job.Key.Length == 0 || pending.Any(entry => entry.Key == job.Key)) return false;
        failed.RemoveAll(entry => entry.Key == job.Key);
        if (pending.Count + failed.Count >= Capacity) return false;
        pending.Add(job);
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
                if (!request.IsCancellationRequested) failed.Add(job with { Problem = DownloadException.Code(ex) });
            }
            if (result != null) Saved?.Invoke(job, result);
            pending.RemoveAt(0);
            current = null;
        }
        Changed?.Invoke();
    }
}
