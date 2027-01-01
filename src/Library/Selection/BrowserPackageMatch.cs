using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Library.Selection;

// Browser downloads don't have a trusted URL-to-file association. A filename alone is never a match.
internal static class BrowserPackageMatch
{
    public static async Task<bool> Accepts(ChartOffer item, FileStream input, CancellationToken token)
    {
        if (item.Format == ChartFormat.Quaver)
        {
            if (item.PackageMd5.Length == 32)
            {
                string checksum = Convert.ToHexString(await MD5.HashDataAsync(input, token));
                if (checksum.Equals(item.PackageMd5, StringComparison.OrdinalIgnoreCase)) return true;
            }
            var set = ChartScanner.Run(input.Name, null, null, token);
            return set.IsComplete && set.Charts.Any(c => c.Metadata.Format == ChartFormat.Quaver &&
                (c.Metadata.BeatmapSetId == item.SetId || c.Metadata.BeatmapId is > 0 &&
                    item.Difficulties.Any(d => d.Id == c.Metadata.BeatmapId)));
        }

        using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count > 100_000) return false;
        long remaining = 128L << 20;
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Length is <= 0 or > ChartIndexer.MaxChartBytes ||
                !ChartReader.IsBms(Path.GetExtension(entry.Name)) || !item.Difficulties.Any(d =>
                    (d.Sha256 is { Length: 64 } || d.Md5 is { Length: 32 }) &&
                    (d.Name.Length == 0 || d.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)))) continue;
            if ((remaining -= entry.Length) < 0) return false;
            using var file = entry.Open();
            byte[] bytes = new byte[(int)entry.Length];
            await file.ReadExactlyAsync(bytes, token);
            string digest = Convert.ToHexString(SHA256.HashData(bytes));
            if (item.Difficulties.Any(d => digest.Equals(d.Sha256, StringComparison.OrdinalIgnoreCase))) return true;
            if (item.Difficulties.Any(d => d.Sha256 is not { Length: 64 } && d.Md5 is { Length: 32 }))
            {
                string md5 = Convert.ToHexString(MD5.HashData(bytes));
                if (item.Difficulties.Any(d => d.Sha256 is not { Length: 64 } &&
                    md5.Equals(d.Md5, StringComparison.OrdinalIgnoreCase))) return true;
            }
        }
        return false;
    }
}
