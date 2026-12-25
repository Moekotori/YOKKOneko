using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Library.Selection;

// The watched library sees only complete archives. A set has one stable directory even if its title changes.
public sealed class DownloadedCharts(string directory) : IChartStore
{
    public static string Folder(string directory) => Path.Combine(directory, "Downloads");

    private string Target(ChartOffer item)
    {
        if (item.SetId > 0) return Path.Combine(Folder(directory), $"osu-{item.SetId}");
        var source = (item.Page ?? item.File!).AbsoluteUri;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..24];
        return Path.Combine(Folder(directory), (item.Format == ChartFormat.Bms ? "bms-" : "osu-") + id);
    }

    private static string Extension(ChartOffer item) => item.Format == ChartFormat.Bms ? ".zip" : ".osz";

    private string? Existing(ChartOffer item)
    {
        string folder = Target(item);
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*" + Extension(item)).FirstOrDefault() : null;
    }

    public bool Contains(ChartOffer item) => Existing(item) != null;

    public async Task<SavedChart> InstallAsync(ChartOffer item, Func<Stream, Task> write,
        Action checking, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Existing(item) is { } existing)
        {
            checking();
            return Inspect(existing, item, true, token);
        }

        var staging = Directory.CreateDirectory(Path.Combine(directory, "incoming"));
        var temp = Path.Combine(staging.FullName, Guid.NewGuid().ToString("N") + Extension(item));
        try
        {
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
                await write(output).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            checking();
            var result = Inspect(temp, item, false, token);
            var folder = Directory.CreateDirectory(Target(item));
            string title = new(result.Title.Where(c => !char.IsControl(c) && !"<>:\"/\\|?*".Contains(c))
                .Take(72).ToArray());
            string prefix = item.Format == ChartFormat.Bms ? "BMS" : item.SetId > 0 ? $"osu! {item.SetId}" : "osu!";
            string path = Path.Combine(folder.FullName, $"{prefix} - {title.TrimEnd(' ', '.')}{Extension(item)}");
            token.ThrowIfCancellationRequested();
            try { File.Move(temp, path); }
            catch (IOException) when (File.Exists(path)) { return Inspect(path, item, true, token); }
            return result;
        }
        finally { File.Delete(temp); }
    }

    private static SavedChart Inspect(string path, ChartOffer item, bool existing, CancellationToken token)
    {
        var scan = ChartScanner.Run(path, null, null, token);
        if (!scan.IsComplete || scan.Charts.Count == 0 && scan.Issues.Count > 0)
            throw new DownloadException("archive");
        foreach (var chart in scan.Charts)
        {
            token.ThrowIfCancellationRequested();
            var m = chart.Metadata;
            if (m.Format != item.Format || !PlayFiles.Supported(chart)) continue;
            // Some old OSZ files have no online IDs. Never use a conflicting positive ID.
            if (item.SetId > 0 && m.BeatmapSetId > 0 && item.SetId != m.BeatmapSetId ||
                item.BeatmapId > 0 && m.BeatmapId != item.BeatmapId) continue;
            if (item.Filtered && !item.Difficulties.Any(d => Matches(chart, d))) continue;
            try
            {
                if (PlayFiles.HasPackedMusic(chart, token))
                    return new(SongHistory.Identity(chart), string.IsNullOrWhiteSpace(m.TitleUnicode)
                        ? m.Title : m.TitleUnicode, existing);
            }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException)
            {
                // A broken difficulty must not hide another working chart in a pack.
            }
        }
        throw new DownloadException(item.Format == ChartFormat.Bms ? "no_bms" : "no_mania");
    }

    private static bool Matches(IndexedChart chart, ChartDifficulty difficulty)
    {
        var m = chart.Metadata;
        if (m.Keys != difficulty.Keys) return false;
        if (m.Format == ChartFormat.OsuMania)
        {
            if (m.BeatmapId > 0 && difficulty.Id > 0) return m.BeatmapId == difficulty.Id;
            return difficulty.Name.Length > 0 && difficulty.Name.Equals(m.Difficulty, StringComparison.OrdinalIgnoreCase);
        }
        if (difficulty.Rating > 0 && double.TryParse(m.PlayLevel, NumberStyles.Float, CultureInfo.InvariantCulture,
            out double level) && level != difficulty.Rating) return false;
        return Path.GetFileName(chart.File.Entry)?.Equals(difficulty.Name, StringComparison.OrdinalIgnoreCase) == true;
    }
}
