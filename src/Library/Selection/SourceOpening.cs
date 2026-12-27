namespace YokkoNeko.Library.Selection;

// Two independent readers let lazer become usable while stable is still walking
// Songs. Each individual walk already limits its own filesystem parallelism.
internal sealed class SourceOpening(IReadOnlyList<MountedSource> sources, LibraryProgress? progress)
{
    private readonly TaskCompletionSource first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CachedVerification? verification;
    private int next = -1;
    public Task Ready => first.Task;
    public void Navigated() => verification?.Navigated();

    public async Task RunAsync(CancellationToken stop, TimeSpan delay = default)
    {
        if (delay > TimeSpan.Zero && sources.All(source => source.HasIndex))
        {
            verification = new(stop);
            await verification.StartAsync(delay).ConfigureAwait(false);
        }
        var work = sources.Count < 2 ? WorkerAsync(stop) : Task.WhenAll(WorkerAsync(stop), WorkerAsync(stop));
        await work.ConfigureAwait(false);
    }

    private async Task WorkerAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            int i = Interlocked.Increment(ref next);
            if (i >= sources.Count) return;
            var source = sources[i];
            if (!source.NeedsValidation) continue;
            try
            {
                if (verification != null) await verification.BeforeSourceAsync().ConfigureAwait(false);
                var opening = source.HasIndex ? null : new OpeningScan(progress?.ForSource(), stop);
                var scan = source.ConnectAsync(true, true, stop, (IProgress<ScanProgress>?)opening ?? verification);
                if (opening != null && await Task.WhenAny(scan, opening.Ready).ConfigureAwait(false) != scan)
                {
                    source.Preview(await opening.Ready.ConfigureAwait(false));
                    first.TrySetResult();
                }
                await scan.ConfigureAwait(false);
                if (!first.Task.IsCompleted && !stop.IsCancellationRequested)
                {
                    string? warning = null;
                    var result = source.Read(null, ref warning, stop);
                    if (result.Charts.Any(PlayFiles.Supported)) first.TrySetResult();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception error) { source.ReportFailure(Runtime.FailureReason.Describe(error)); }
        }
    }
}
