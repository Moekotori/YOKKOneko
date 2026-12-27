namespace YokkoNeko.Library.Selection;

// One complete, read-only selection. No live mounts, history, textures or audio.
public sealed class CachedSelection : IDisposable
{
    public const int ChartLimit = 50000;
    private readonly List<(string Root, ScanResult Scan)> entries = [];
    private int count;
    private readonly CancellationTokenSource preparing = new();
    private Task<SongIndex?>? index;
    internal IEnumerable<(string Root, ScanResult Scan)> Entries => entries;

    internal void Add(string root, ScanResult scan)
    {
        if (count > ChartLimit) return;
        count += scan.Charts.Count;
        if (!scan.IsComplete || scan.IsOpening || scan.IsOffline || count > ChartLimit)
        {
            count = ChartLimit + 1;
            entries.Clear();
            return;
        }
        entries.Add((root, scan));
    }

    private bool Matches(LibrarySources sources)
    {
        if (entries.Count == 0 || count == 0 || sources.Active == LibrarySources.BuiltIn) return false;
        string[] roots = sources.Active == LibrarySources.All ? sources.Roots : [sources.Active];
        return entries.Select(entry => entry.Root).SequenceEqual(roots, LibrarySources.Paths);
    }

    // The home player can start as soon as sampling finishes. Entering Play early joins
    // the same disk read, even if the home page has already cancelled its own callback.
    public Task<HomeSongs> StartAsync(string directory)
    {
        if (index != null) throw new InvalidOperationException("issue.library.started");
        var token = preparing.Token;
        var tracks = Task.Run(() => HomeSongs.Read(directory, null, token, this), token);
        index = Task.Run(async () =>
        {
            await tracks.ConfigureAwait(false);
            if (entries.Count == 0) return null;
            return entries.Count == 1 ? new SongIndex(entries[0].Scan, token)
                : SongIndex.Combine(entries.Select(entry => entry.Scan).ToArray(), token);
        }, token);
        return tracks;
    }

    internal async Task<SongIndex?> RestoreAsync(LibrarySources sources, CancellationToken token)
    {
        if (index == null) return null;
        try
        {
            var ready = await index.WaitAsync(token).ConfigureAwait(false);
            return Matches(sources) ? ready : null;
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }

    public void Dispose()
    {
        preparing.Cancel();
        preparing.Dispose();
    }
}
