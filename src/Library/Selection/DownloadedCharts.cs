using System.Globalization;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Library.Selection;

// The watched library sees only complete archives. A set has one stable directory even if its title changes.
public sealed class DownloadedCharts(string directory) : IChartStore
{
    public static string Folder(string directory) => Path.Combine(directory, "Downloads");

    private string Target(ChartOffer item) => Path.Combine(Folder(directory), item.PackageKey);

    private static string Extension(ChartOffer item) => item.Format switch
    {
        ChartFormat.OsuMania => item.IsOsuPack ? ".zip" : ".osz",
        ChartFormat.Quaver => ".qp",
        ChartFormat.Malody => ".mcz",
        ChartFormat.Etterna => ".smzip",
        _ => ".zip"
    };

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
        DownloadImport.CheckSource(directory);
        if (Existing(item) is { } existing)
        {
            checking();
            return DownloadImport.Publish(directory, existing, Inspect(existing, item, true, token), token);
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
            string prefix = item.Format switch
            {
                ChartFormat.Bms => item.Listing == ChartListing.Pms ? "PMS" : "BMS",
                ChartFormat.OsuMania => "osu!", _ => item.Game
            };
            if (item.SetId > 0) prefix += $" {item.SetId}";
            string path = Path.Combine(folder.FullName, $"{prefix} - {title.TrimEnd(' ', '.')}{Extension(item)}");
            token.ThrowIfCancellationRequested();
            try { File.Move(temp, path); }
            catch (IOException) when (File.Exists(path)) { result = Inspect(path, item, true, token); }
            // The move commits a verified archive. Finish its registration even if the page closes now.
            return DownloadImport.Publish(directory, path, result, CancellationToken.None);
        }
        finally { File.Delete(temp); }
    }

    private static SavedChart Inspect(string path, ChartOffer item, bool existing, CancellationToken token)
    {
        var scan = ChartScanner.Run(path, null, null, token);
        if (!scan.IsComplete || scan.Charts.Count == 0 && scan.Issues.Count > 0)
            throw new DownloadException("archive");
        if (item.IsOsuPack && item.SongCount > 0 && !CompletePack(scan, item.SongCount))
            throw new DownloadException("pack_incomplete", retryable: true);
        bool missingTrack = false;
        SavedChart? virtualTrack = null;
        foreach (var chart in scan.Charts)
        {
            token.ThrowIfCancellationRequested();
            var m = chart.Metadata;
            if (m.Format != item.Format || !PlayFiles.SupportsLayout(chart)) continue;
            if (item.Listing == ChartListing.Pms && m.Keys != 9) continue;
            // Some old OSZ files have no online IDs. Never use a conflicting positive ID.
            if (item.SetId > 0 && m.BeatmapSetId > 0 && item.SetId != m.BeatmapSetId ||
                item.BeatmapId > 0 && m.BeatmapId != item.BeatmapId) continue;
            if (item.Filtered && !item.Difficulties.Any(d => Matches(chart, d))) continue;
            if (!PlayFiles.Supported(chart))
            {
                missingTrack |= chart.Audio == null;
                continue;
            }
            bool silent = PlayFiles.IsVirtual(chart);
            if (silent && virtualTrack != null) continue;
            try
            {
                if (PlayFiles.HasPackedMusic(chart, token))
                {
                    string song = string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode;
                    string title = item.IsOsuPack || item.SongCount > 1 ? item.Title : song;
                    var saved = new SavedChart(SongHistory.Identity(chart), title, existing);
                    if (!silent) return saved;
                    virtualTrack = saved;
                }
            }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException)
            {
                // A broken difficulty must not hide another working chart in a pack.
            }
        }
        if (virtualTrack != null) return virtualTrack;
        if (missingTrack) throw new DownloadException("missing_audio", retryable: true);
        throw new DownloadException(item.Format switch
        {
            ChartFormat.Bms when item.Listing == ChartListing.Pms => "no_pms",
            ChartFormat.Bms => "no_bms", ChartFormat.OsuMania => "no_mania", _ => "no_keys"
        });
    }

    // A generated ZIP can have a valid directory yet omit one or more sets. Count sets,
    // not difficulties, including OSZs whose key modes the player cannot open.
    private static bool CompletePack(ScanResult scan, int expected)
    {
        var mania = scan.Charts.Where(c => c.Metadata.Format == ChartFormat.OsuMania);
        var members = mania.Select(c => c.File).Concat(scan.SkippedFiles)
            .Select(file => file.Container)
            .Where(name => name?.EndsWith(".osz", StringComparison.OrdinalIgnoreCase) == true)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (members > 0) return members >= expected;
        return mania.Select(c => c.Metadata.BeatmapSetId).Where(id => id > 0).Distinct().Count() >= expected;
    }

    private static bool Matches(IndexedChart chart, ChartDifficulty difficulty)
    {
        var m = chart.Metadata;
        if (m.Keys != difficulty.Keys) return false;
        if (m.Format is ChartFormat.OsuMania or ChartFormat.Quaver)
        {
            if (m.BeatmapId > 0 && difficulty.Id > 0) return m.BeatmapId == difficulty.Id;
            return difficulty.Name.Length > 0 && difficulty.Name.Equals(m.Difficulty, StringComparison.OrdinalIgnoreCase);
        }
        if (difficulty.Sha256 is { Length: 64 })
            return difficulty.Sha256.Equals(chart.Sha256, StringComparison.OrdinalIgnoreCase);
        if (difficulty.Rating > 0 && double.TryParse(m.PlayLevel, NumberStyles.Float, CultureInfo.InvariantCulture,
            out double level) && level != difficulty.Rating) return false;
        return Path.GetFileName(chart.File.Entry)?.Equals(difficulty.Name, StringComparison.OrdinalIgnoreCase) == true;
    }
}
