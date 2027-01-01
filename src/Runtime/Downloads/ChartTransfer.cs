namespace YokkoNeko.Runtime.Downloads;

// Each attempt has a fresh staging file. Validation and lookup of an existing package
// always use the original work and difficulty, independent of the selected mirror.
internal static class ChartTransfer
{
    public static async Task<SavedChart> InstallAsync(IChartFeed feed, IChartStore store, ChartOffer item,
        string mirror, Action<TransferProgress> progress, CancellationToken token)
    {
        var sources = item.Sources;
        Uri? eventPage = item.BmsEvent;
        Exception? previous = null;
        if (item.HasOsuMirrors && mirror.Length != 0)
        {
            sources = Array.FindAll(sources, source => source.Name == mirror);
            if (sources.Length == 0) throw new DownloadException("link");
        }
        for (int index = 0; ; index++)
        {
            token.ThrowIfCancellationRequested();
            ChartSource? current = null;
            async Task Write(Stream output)
            {
                // Resolve only after the store has checked for an already installed copy.
                if (index == 0 && sources.Length == 0 && (item.PendingBmsId != null || item.PendingBmsHash != null))
                {
                    try
                    {
                        var work = await feed.ResolveBmsAsync(item, token);
                        sources = work?.Sources ?? [];
                        eventPage ??= work?.BmsEvent;
                    }
                    catch (Exception e) when (eventPage != null && !token.IsCancellationRequested &&
                        (e is DownloadException { Message: "no_link" or "service" } or HttpRequestException or OperationCanceledException))
                    {
                        // A curated event entry can outlive the catalog. A known sabun must still stop here.
                        previous = e;
                    }
                }
                if (index == sources.Length && eventPage != null)
                {
                    progress(new(0, 0, Source: eventPage.IdnHost));
                    try
                    {
                        var extra = await feed.EventSourcesAsync(eventPage, token);
                        sources = sources.Concat(extra).DistinctBy(s => s.Address).ToArray();
                    }
                    catch (Exception e) when (previous != null && !token.IsCancellationRequested &&
                        e is DownloadException or HttpRequestException or OperationCanceledException)
                    {
                        // Preserve the original failure and its browser handoff.
                    }
                    eventPage = null;
                    token.ThrowIfCancellationRequested();
                }
                if (index >= sources.Length) throw previous ?? new DownloadException("no_link");
                current = sources[index];
                progress(new(0, 0, Source: current.Name));
                token.ThrowIfCancellationRequested();
                await feed.CopyAsync(current.Address, output, p => progress(p with { Source = current.Name }), token);
            }
            try
            {
                return await store.InstallAsync(item, Write,
                    () => progress(new(0, 0, Checking: true, Source: current?.Name ?? "")), token);
            }
            catch (Exception e) when (current != null && (index + 1 < sources.Length || eventPage != null) &&
                !token.IsCancellationRequested && CanTryNext(e))
            {
                previous = e;
            }
        }
    }

    private static bool CanTryNext(Exception error) => error switch
    {
        HttpRequestException or OperationCanceledException => true,
        DownloadException e => e.Retryable || e.Message is "webpage" or "archive" or "no_mania" or "no_bms" or "no_pms" or "no_keys",
        _ => false
    };
}
