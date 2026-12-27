using System.Text.Json;
using YokkoNeko.Library.Index;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Library.Selection;

// The queue publishes a success only after the downloaded difficulty can be restored from the library.
internal static class DownloadImport
{
    public static void CheckSource(string directory)
    {
        try
        {
            var sources = LibrarySources.ReadForUpdate(directory);
            if (sources.TrySelectPath(DownloadedCharts.Folder(directory), false, out _) == null)
                throw new DownloadException("library_full");
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            throw new DownloadException("import_failed");
        }
    }

    public static SavedChart Publish(string directory, string path, SavedChart saved, CancellationToken token)
    {
        string root = Path.GetFullPath(DownloadedCharts.Folder(directory));
        path = Path.GetFullPath(path);
        var previous = SongIndexCache.Read(directory, root, token);
        // A completed package touches exactly one subfolder. Reuse all other sets and their metadata.
        var changes = previous is { RefreshZipMembers: false }
            ? new HashSet<string>(LibrarySources.Paths) { path } : null;
        var scan = ChartScanner.Run(root, previous, null, token, changes);
        if (!scan.IsComplete || !scan.Charts.Any(chart => LibrarySources.Paths.Equals(chart.File.Path, path) &&
            PlayFiles.Supported(chart) && SongHistory.Identity(chart) == saved.Identity))
            throw new DownloadException("import_failed");
        if (previous == null || !IndexSnapshot.Same(previous, scan, token))
            SongIndexCache.Save(directory, root, scan, token);
        token.ThrowIfCancellationRequested();
        try
        {
            if (!LibrarySources.Register(directory, root, saved.Identity)) throw new DownloadException("library_full");
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            throw new DownloadException("import_failed");
        }
        return saved;
    }
}
