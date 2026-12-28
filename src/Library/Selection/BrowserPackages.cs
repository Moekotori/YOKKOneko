using System.Threading.Channels;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Library.Selection;

// One user-initiated browser transfer. Never enumerate the user's existing downloads or move their files.
public sealed class BrowserPackages(string folder, Func<Uri, CancellationToken, Task<bool>> open) : IChartBrowser
{
    public async Task CopyAsync(ChartOffer item, Stream output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        bool quaver = item.Format == ChartFormat.Quaver && item.SetId > 0;
        Uri address = quaver ? new($"https://quavergame.com/download/mapset/{item.SetId}") :
            item.Format == ChartFormat.Bms && item.Page is { Scheme: "https", Host: "bmssearch.net" } page
                ? page : throw new DownloadException("link");
        if (!quaver && item.BrowserPage is { Scheme: "https", Host: "drive.google.com", AbsolutePath: "/uc",
            IsDefaultPort: true, UserInfo.Length: 0 } drive) address = drive;
        if (!quaver && !item.HasChartDigest) throw new DownloadException("no_link");
        if (!Directory.Exists(folder)) throw new DownloadException("browser_folder");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var files = Channel.CreateBounded<(string Path, bool New)>(new BoundedChannelOptions(32)
        {
            SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest
        });
        string extension = quaver ? ".qp" : ".zip";
        using var watcher = new FileSystemWatcher(folder, "*" + extension)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
        };
        void Arrived(object sender, FileSystemEventArgs e)
        {
            if (e.FullPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                files.Writer.TryWrite((e.FullPath, e.ChangeType != WatcherChangeTypes.Changed));
        }
        watcher.Created += Arrived;
        watcher.Renamed += Arrived;
        watcher.Changed += Arrived;
        watcher.Error += (_, _) => files.Writer.TryComplete();
        try { watcher.EnableRaisingEvents = true; }
        catch (Exception e) when (ScanBuilder.FileError(e)) { throw new DownloadException("browser_folder"); }
        try
        {
            if (!await open(address, timeout.Token)) throw new DownloadException("link");
            // Some browsers create the final name before writing the bytes. Retry only names that
            // first arrived during this transfer, never a pre-existing file that was merely edited.
            var arrivals = new HashSet<string>(LibrarySources.Paths);
            await foreach (var (path, added) in files.Reader.ReadAllAsync(timeout.Token))
            {
                if (added)
                {
                    if (arrivals.Count >= 32) arrivals.Remove(arrivals.First());
                    arrivals.Add(path);
                }
                else if (!arrivals.Contains(path)) continue;
                await using var input = await MatchAsync(path, item, timeout.Token);
                if (input == null) continue;
                // Keep the same read handle between identification and the copy into private staging.
                input.Position = 0;
                await input.CopyToAsync(output, token);
                return;
            }
            throw new DownloadException("browser_folder");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new DownloadException("browser_timeout");
        }
    }

    private static async Task<FileStream?> MatchAsync(string path, ChartOffer item, CancellationToken token)
    {
        // Browsers normally rename a temporary file. Allow short-lived locks while the final name settles.
        for (int i = 0; i < 8; i++)
        {
            token.ThrowIfCancellationRequested();
            FileStream? input = null;
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
                input = file.OpenRead();
                if (input.Length > ChartDownloads.PackageLimit) return null;
                if (input.Length > 0)
                {
                    if (!await BrowserPackageMatch.Accepts(item, input, token)) return null;
                    var matched = input;
                    input = null;
                    return matched;
                }
            }
            catch (IOException) { }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException) { return null; }
            finally { input?.Dispose(); }
            await Task.Delay(125, token);
        }
        return null;
    }
}
