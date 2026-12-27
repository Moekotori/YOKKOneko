namespace YokkoNeko.Runtime.Downloads;

// Each attempt has a fresh staging file. Validation and lookup of an existing package
// always use the original work and difficulty, independent of the selected mirror.
internal static class ChartTransfer
{
    public static async Task<SavedChart> InstallAsync(IChartFeed feed, IChartStore store, ChartOffer item,
        string mirror, Action<TransferProgress> progress, CancellationToken token)
    {
        var sources = item.Sources;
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
                if (sources.Length == 0 && item.PendingBmsId is { } id)
                    sources = await feed.ResolveAsync(id, token);
                if (sources.Length == 0) throw new DownloadException("no_link");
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
            catch (Exception e) when (current != null && index + 1 < sources.Length &&
                !token.IsCancellationRequested && CanTryNext(e))
            {
                // Only automatic mode can have another candidate.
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
