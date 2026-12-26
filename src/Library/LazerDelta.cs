namespace YokkoNeko.Library;

// Only a continuous watcher can vouch for unchanged blobs. Keep reading live Realm
// metadata and file links, even when the chart hash hasn't changed (stars, visibility,
// collections and replacement audio are independent of the chart body).
internal sealed class LazerDelta
{
    private readonly Dictionary<string, IndexedChart> charts;
    private readonly Dictionary<string, LibraryFile> assets;

    private LazerDelta(ScanResult previous, HashSet<string> changes, CancellationToken token)
    {
        charts = new(previous.Charts.Count, changes.Comparer);
        assets = new(previous.Sets.Count * 2, changes.Comparer);
        foreach (var chart in previous.Charts)
        {
            token.ThrowIfCancellationRequested();
            if (!changes.Contains(chart.File.Path)) charts.TryAdd(chart.File.Path, chart);
            if (chart.Audio is { } audio && !changes.Contains(audio.Path)) assets.TryAdd(audio.Path, audio);
            if (chart.Background is { } image && !changes.Contains(image.Path)) assets.TryAdd(image.Path, image);
        }
    }

    public static LazerDelta? Create(string database, ScanResult? previous, HashSet<string>? changes,
        CancellationToken token)
    {
        if (changes == null || previous is not { IsComplete: true } || previous.LazerDatabase != database)
            return null;
        // A directory event can invalidate a whole subtree. Recheck all paths then,
        // as on initial open, manual verification, overflow or a storage move.
        foreach (var path in changes)
            if (!changes.Comparer.Equals(database, path) && Path.GetFileName(path).Length != 64) return null;
        return new(previous, changes, token);
    }

    public IndexedChart? Chart(string path) => charts.GetValueOrDefault(path);
    public LibraryFile? Asset(string path) => assets.GetValueOrDefault(path);
}
