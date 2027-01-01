namespace YokkoNeko.Library.Selection;

// Only used by worker scans that already have a complete, usable index.
// The main thread publishes input times and never waits on a scanner.
internal sealed class CachedVerification(CancellationToken stop) : IProgress<ScanProgress>
{
    // A preview can be playing between repeated keys. Don't start a new
    // database batch in the middle of that hand-off.
    private const int NavigationQuietMs = 400;
    private long lastNavigation = Environment.TickCount64;
    private long yieldUntil;

    public void Navigated() => Volatile.Write(ref lastNavigation, Environment.TickCount64);

    private int Remaining(long deadline, long quietMs) =>
        (int)Math.Max(0, Math.Min(deadline, Volatile.Read(ref lastNavigation) + quietMs) - Environment.TickCount64);

    public async Task StartAsync(TimeSpan delay)
    {
        await WaitAsync(Environment.TickCount64 + 6000, (long)delay.TotalMilliseconds).ConfigureAwait(false);
        yieldUntil = Environment.TickCount64 + 3000;
    }

    // Opening a database can allocate heavily before its first progress report.
    // Use the same deadline as later batches, shared by both workers and all roots.
    public Task BeforeSourceAsync() => WaitAsync(yieldUntil, NavigationQuietMs);

    private async Task WaitAsync(long deadline, long quietMs)
    {
        int wait;
        while ((wait = Remaining(deadline, quietMs)) > 0)
            await Task.Delay(wait, stop).ConfigureAwait(false);
        stop.ThrowIfCancellationRequested();
    }

    // Synchronous batch boundary. Yield only on new navigation, with a hard
    // deadline across all sources even if an arrow key stays down.
    public void Report(ScanProgress value)
    {
        int wait = Remaining(yieldUntil, NavigationQuietMs);
        if (wait == 0) return;
        using var paused = new ManualResetEventSlim(false, spinCount: 0);
        do { paused.Wait(wait, stop); }
        while ((wait = Remaining(yieldUntil, NavigationQuietMs)) > 0);
    }
}
