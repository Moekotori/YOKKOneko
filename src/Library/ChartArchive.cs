using System.Buffers;
using System.IO.Compression;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal static class ChartArchive
{
    public static bool IsPackage(ReadOnlySpan<char> ext) =>
        ext.Equals(".osz", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".mcz", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".qp", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".smzip", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".zip", StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string package, string ext) => package switch
    {
        ".osz" => ext.Equals(".osu", StringComparison.OrdinalIgnoreCase),
        ".mcz" => ext.Equals(".mc", StringComparison.OrdinalIgnoreCase),
        ".qp" => ext.Equals(".qua", StringComparison.OrdinalIgnoreCase),
        ".smzip" => ChartReader.IsSimfile(ext),
        _ => ChartReader.IsPlayableFormat(ext)
    };

    internal static string Folder(string name) => name[..(name.LastIndexOf('/') + 1)];

    internal static ZipArchive? Open(Stream input, LibraryFile file, CancellationToken token)
    {
        if (file.Entry == null) return null;
        if (file.Container == null) return new ZipArchive(input, ZipArchiveMode.Read, true);
        using var outer = new ZipArchive(input, ZipArchiveMode.Read, true);
        var member = outer.GetEntry(file.Container) ?? throw new InvalidDataException("Missing nested map package.");
        return OpenInner(member, token);
    }

    // ZipArchive needs seeking. Keep only one bounded, pooled inner archive per reader.
    private sealed class PackageBuffer(byte[] data, int length) : MemoryStream(data, 0, length, writable: false)
    {
        private byte[]? rented = data;
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (Interlocked.Exchange(ref rented, null) is { } buffer) ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static ZipArchive OpenInner(ZipArchiveEntry member, CancellationToken token)
    {
        if (member.Length is <= 0 or > 64 * 1024 * 1024)
            throw new InvalidDataException("Invalid nested package size (64 MiB limit).");
        token.ThrowIfCancellationRequested();
        int length = (int)member.Length;
        var bytes = ArrayPool<byte>.Shared.Rent(length);
        var buffer = new PackageBuffer(bytes, length);
        try
        {
            using var source = member.Open();
            for (int pos = 0; pos < length; pos += 65536)
            {
                token.ThrowIfCancellationRequested();
                source.ReadExactly(bytes.AsSpan(pos, Math.Min(65536, length - pos)));
            }
            if (source.ReadByte() != -1) throw new InvalidDataException("Incorrect nested package length.");
            return new ZipArchive(buffer, ZipArchiveMode.Read);
        }
        catch { buffer.Dispose(); throw; }
    }

    public static void Read(FileInfo package, ChartIndexer index, ScanBuilder scan, CancellationToken token)
    {
        try
        {
            if (index.ReusePackage(package)) return;
            using var input = package.OpenRead();
            Span<byte> prefixBytes = stackalloc byte[5];
            if (input.Read(prefixBytes) == 5 && prefixBytes.SequenceEqual("HTTP/"u8))
            {
                scan.Skip(new(package.FullName));
                return;
            }
            input.Position = 0;
            using var zip = new ZipArchive(input, ZipArchiveMode.Read);
            long charts = 128L << 20;
            int members = 100_000;
            IndexArchive(zip, package, null, index, scan, token, ref charts, ref members);
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            if (e is IOException) scan.Incomplete(package.FullName, e.Message);
            else scan.Warning(new(package.FullName), e.Message);
        }
    }

    private static void IndexArchive(ZipArchive zip, FileInfo package, string? nested, ChartIndexer index,
        ScanBuilder scan, CancellationToken token, ref long chartBudget, ref int memberBudget)
    {
        LibraryFile FileFor(string entry) => new(package.FullName, entry) { Container = nested };
        string format = Path.GetExtension(nested ?? package.Name).ToLowerInvariant();
        var source = format == ".osz" ? ChartSource.Osz : ChartSource.Archive;
        var members = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var tracks = new Dictionary<string, LibraryFile?>(StringComparer.OrdinalIgnoreCase);
        if ((memberBudget -= zip.Entries.Count) < 0) throw new InvalidDataException("压缩包文件过多");
        foreach (var member in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (member.Name.Length == 0) continue;
            if (LibraryPaths.RelativeName(member.FullName) is not { } name || !members.TryAdd(name, member))
                scan.Warning(FileFor(member.FullName), "Invalid or duplicate archive member.");
            else if (PlayFiles.IsAudio(name))
            {
                string folder = Folder(name);
                if (!tracks.TryAdd(folder, FileFor(member.FullName))) tracks[folder] = null;
            }
        }
        long packageBudget = 2L << 30;
        foreach (var (name, member) in members)
        {
            token.ThrowIfCancellationRequested();
            string extension = Path.GetExtension(name);
            if (nested == null && format == ".zip" && IsPackage(extension))
            {
                if (member.Length > packageBudget) throw new InvalidDataException("Map pack exceeds 2 GiB.");
                packageBudget -= member.Length;
                try
                {
                    using var inner = OpenInner(member, token);
                    IndexArchive(inner, package, member.FullName, index, scan, token, ref chartBudget, ref memberBudget);
                }
                catch (Exception ex) when (ScanBuilder.FileError(ex) && chartBudget >= 0 && memberBudget >= 0)
                {
                    scan.Warning(FileFor(member.FullName), ex.Message);
                }
                continue;
            }
            if (!Contains(format, extension)) continue;
            if (member.Length > ChartIndexer.MaxChartBytes)
            {
                scan.Warning(FileFor(member.FullName), "Chart exceeds the size limit.");
                continue;
            }
            if ((chartBudget -= member.Length) < 0) throw new InvalidDataException("Package chart size limit exceeded.");
            string prefix = Folder(name);
            index.ReadChart(source, FileFor(member.FullName), package, extension, member,
                asset => members.TryGetValue(prefix + asset, out var entry) ? FileFor(entry.FullName) : null,
                () => tracks.GetValueOrDefault(prefix));
        }
    }
}
