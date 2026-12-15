using System.IO.Compression;

namespace YokkoNeko.Library;

internal static class OszSource
{
    public static void Read(FileInfo package, ChartIndexer index, ScanBuilder scan, CancellationToken token)
    {
        try
        {
            string path = package.FullName;
            using var input = package.OpenRead();
            Span<byte> prefixBytes = stackalloc byte[5];
            if (input.Read(prefixBytes) == 5 && prefixBytes.SequenceEqual("HTTP/"u8))
            {
                // Failed downloads sometimes leave an HTTP response with an .osz extension.
                scan.Skip(new(path));
                return;
            }
            input.Position = 0;
            using var zip = new ZipArchive(input, ZipArchiveMode.Read);
            var members = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var member in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (member.Name.Length == 0) continue;
                if (LibraryPaths.RelativeName(member.FullName) is not { } name || !members.TryAdd(name, member))
                    scan.Warning(new(path, member.FullName), "Invalid or duplicate archive member.");
            }

            long total = 0;
            foreach (var (name, member) in members)
            {
                if (!name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)) continue;
                token.ThrowIfCancellationRequested();
                if (member.Length > ChartIndexer.MaxChartBytes)
                {
                    scan.Warning(new(path, member.FullName), "Chart exceeds the size limit.");
                    continue;
                }
                total += member.Length;
                if (total > 128 * 1024 * 1024) throw new InvalidDataException("Package chart size limit exceeded.");
                string prefix = name[..(name.LastIndexOf('/') + 1)];
                index.ReadChart(ChartSource.Osz, new(path, member.FullName), package, ".osu", member,
                    asset => members.TryGetValue(prefix + asset, out var entry) ? new(path, entry.FullName) : null);
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            if (e is IOException) scan.Incomplete(package.FullName, e.Message);
            else scan.Warning(new(package.FullName), e.Message);
        }
    }
}
