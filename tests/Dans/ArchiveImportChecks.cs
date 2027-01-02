using System.IO.Compression;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using static Checks;

internal static class ArchiveImportChecks
{
    // Both synthetic packs contain one BME, a silent WAV and a nested OSZ
    // with a two-part 4K marathon and another silent WAV.
    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("yokko-archive-");
        try
        {
            foreach (string ext in new[] { "rar", "7z" })
            {
                string path = Path.Combine(temp.FullName, "段位." + ext.ToUpperInvariant());
                File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", "mixed." + ext), path);
                var drop = DroppedFiles.Identify([path, path], default);
                Check(drop.Songs.SequenceEqual([path]), "recognize " + ext);
                var result = await MountedSongs.OpenDropAsync(temp.FullName, LibrarySources.Read(temp.FullName),
                    drop.Songs, true, new(), default, courseImport: true);
                using var mounted = result.Library ?? throw new Exception(ext + " rejected: " + result.Warning);
                var charts = mounted.Read(null).Songs.Charts;
                Verify(charts, ext);
                using var again = await MountedSongs.OpenAsync(temp.FullName, mounted.Sources, "");
                Verify(again.Read(null).Songs.Charts, ext);
                string outer = path + ".zip";
                using (var zip = ZipFile.Open(outer, ZipArchiveMode.Create)) zip.CreateEntryFromFile(path, "in." + ext);
                var scan = await ChartScanner.ScanAsync(outer);
                Check(scan.Charts.Count == 1 && scan.Charts[0].Metadata.Format == ChartFormat.Bms, "nested " + ext);
                using var nested = PlayFiles.Open(scan.Charts[0], default);
                Check(nested.SamplePaths.Any(File.Exists), "nested samples " + ext);
                File.WriteAllText(path, "broken archive");
                var invalid = await ChartScanner.ScanAsync(path);
                Check(invalid.Charts.Count == 0 && invalid.Issues.Count > 0, "reject damaged " + ext);
            }
        }
        finally { temp.Delete(true); }
    }

    private static void Verify(IndexedChart[] charts, string ext)
    {
        Check(charts.Length == 2, "BME and nested OSZ in " + ext);
        var dir = new DanDirectory(charts, JudgeStyle.OsuStable);
        Check(dir.Entries is [{ Keys: 4, Songs.Length: 2 }], "recognize marathon in " + ext);
        var before = new DanImportSnapshot(new DanDirectory([], JudgeStyle.OsuStable), 0);
        var added = before.Compare(dir, "not in filter", -1, "");
        Check(added is { Grade: 0, Improved: 1, Completed: 1, Outside: true } &&
            added.Chart == dir.Entries[0].Tracks[0].Index, "focus non-BMS result from BMS filter");
        Check(new DanImportSnapshot(dir, 0).Compare(dir, "", 0, "").Improved == 0, "no duplicate courses");
        using var play = PlayFiles.Open(charts[dir.Entries[0].Tracks[0].Index], default);
        Check(play.Chart.Count == 142 && File.Exists(play.AudioPath), "nested OSZ audio in " + ext);
        using var samples = PlayFiles.Open(charts.Single(c => c.Metadata.Format == ChartFormat.Bms), default);
        Check(samples.SamplePaths.Any(File.Exists), "BMS samples in " + ext);
    }
}
