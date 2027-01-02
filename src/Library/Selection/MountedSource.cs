using YokkoNeko.Library.Index;

namespace YokkoNeko.Library.Selection;

// A source starts with a disk snapshot or a live mount. The old snapshot is
// retained only until a complete scan takes over, including when a drive goes offline.
internal sealed class MountedSource(string root, ScanResult? seed, Action changed) : IDisposable
{
    private readonly object gate = new();
    private LibraryMount? mount;
    private ScanResult? interim;
    private ScanResult? fallback = seed;
    private ScanResult? saved = seed;
    private IndexBasis? basis = seed?.CacheBasis;
    private string? failure;
    private bool disposed;
    private static readonly ScanResult Waiting = new([], [], default, false) { IsOpening = true };

    public bool NeedsValidation => mount == null;
    public string Root => root;
    public bool HasIndex { get; } = seed is { Charts.Count: > 0 };
    public bool Watching(string path)
    {
        if (!LibrarySources.Paths.Equals(root, path)) return false;
        lock (gate) return !disposed && failure == null && mount?.Watching == true;
    }

    public void Preview(ScanResult batch)
    {
        lock (gate)
        {
            if (mount != null || disposed) return;
            interim = batch;
            changed();
        }
    }

    public async Task ConnectAsync(bool watch, bool background, CancellationToken token,
        IProgress<ScanProgress>? progress = null, bool rebuild = false)
    {
        var previous = fallback;
        if (background && HasIndex && previous?.LazerDatabase == null)
            progress = new StableCatchUp(progress, Preview);
        var next = await LibraryMount.MountAsync(root, progress, autoSync: watch, seed: previous,
            cancellationToken: token, rebuild: rebuild).ConfigureAwait(false);
        try
        {
            var first = next.Snapshot;
            bool same = previous != null && ReferenceEquals(previous.Charts, first.Charts);
            lock (gate)
            {
                if (disposed) { next.Dispose(); return; }
                next.Refreshed += Refreshed;
                var current = next.Snapshot;
                same &= ReferenceEquals(first, current) && interim == null;
                interim = null;
                if (current.IsComplete)
                {
                    fallback = null;
                    saved = same ? current : null;
                }
                else
                {
                    failure = FirstIssue(current);
                    if (fallback is { IsComplete: false }) fallback = null;
                }
                mount = next;
                if (background && (!same || next.WatchError != null)) changed();
            }
        }
        catch { next.Dispose(); throw; }
    }

    private void Refreshed(ScanResult result)
    {
        lock (gate)
        {
            if (disposed) return;
            if (result.IsComplete)
            {
                if (failure == null && fallback == null && ReferenceEquals(result.Charts, saved?.Charts))
                {
                    saved = result;
                    return;
                }
                fallback = null;
                failure = null;
            }
            else
            {
                var error = FirstIssue(result);
                if (error == failure) return;
                failure = error;
            }
            changed();
        }
    }

    private static string? FirstIssue(ScanResult scan)
    {
        if (scan.Issues.FirstOrDefault() is not { } issue) return null;
        var name = Path.GetFileName(issue.File.Entry ?? issue.File.Path);
        // Older snapshots stored exception prose. Keep the cache usable until
        // the next scan, without leaking that prose in a different locale.
        var reason = Core.Issue.FromMessage(issue.Reason) ?? "issue.library.cached";
        return string.IsNullOrEmpty(name) ? reason : Core.Issue.With("issue.file", name, reason);
    }

    public void ReportFailure(string message)
    {
        lock (gate)
        {
            if (disposed) return;
            interim = null;
            failure = message;
            if (fallback is not { IsComplete: true })
                fallback = new([], [new(new(root), message)], default, false);
            changed();
        }
    }

    public ScanResult Read(string? directory, ref string? warning, CancellationToken token)
    {
        ScanResult scan;
        ScanResult? last;
        IndexBasis? previous;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            scan = interim ?? fallback ?? mount?.Snapshot ?? Waiting;
            warning ??= failure ?? FirstIssue(scan) ?? mount?.WatchError;
            if (failure != null) return scan with { IsOffline = true };
            last = saved;
            previous = basis;
            if (directory == null || !scan.IsComplete || ReferenceEquals(scan, last)) return scan;
        }
        if (last == null || !IndexSnapshot.Same(last, scan, token))
            previous = SongIndexCache.Save(directory, root, scan, token, previous);
        lock (gate)
            if (!disposed && ReferenceEquals(mount?.Snapshot, scan))
            {
                saved = scan;
                basis = previous;
            }
        return scan;
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            if (mount != null) mount.Refreshed -= Refreshed;
            mount?.Dispose();
            interim = fallback = saved = null;
            basis = null;
        }
    }
}
