using YokkoNeko.Library.Index;

namespace YokkoNeko.Library.Selection;

// Per-root counts precede cross-library merging. Never open a mount or build a search index here.
public sealed record SourceSummary(int Songs, int Charts, int[] Keys, int Double, string[] Formats,
    bool Downloads, bool Offline)
{
    public IndexedChart[] Artwork { get; init; } = [];

    public static SourceSummary Read(string directory, string root, MountedSongs? mounted, CancellationToken token)
    {
        var live = mounted?.Snapshot(root, token);
        var scan = live is { IsComplete: true } ? live : SongIndexCache.Read(directory, root, token);
        bool downloads = LibrarySources.Paths.Equals(root, DownloadedCharts.Folder(directory));
        bool offline = live?.IsOffline == true || !(Directory.Exists(root) || File.Exists(root));
        if (scan == null) return new(-1, -1, [], 0, [], downloads, offline);

        var sets = CombinedSongs.IfDuplicates(scan, token)?.Sets(token) ?? scan.Sets;
        var formats = new Dictionary<string, int>();
        var artwork = new SourceArtwork();
        int songs = 0, charts = 0, doubles = 0;
        var keys = new int[21];
        foreach (var set in sets)
        {
            token.ThrowIfCancellationRequested();
            int before = charts;
            foreach (var chart in set.Difficulties)
            {
                if (!PlayFiles.Supported(chart)) continue;
                charts++;
                string format = chart.FormatName;
                formats[format] = formats.GetValueOrDefault(format) + 1;
                if (chart.Metadata.Bms().Double) doubles++;
                else if (chart.Metadata.Keys is >= 1 and <= 20 and int width) keys[width]++;
            }
            if (charts > before)
            {
                songs++;
                artwork.Include(set);
            }
        }
        return new(songs, charts, keys, doubles, formats.OrderByDescending(x => x.Value).Select(x => x.Key).ToArray(),
            downloads, offline) { Artwork = artwork.Sample() };
    }
}
