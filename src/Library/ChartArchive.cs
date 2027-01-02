using System.Buffers;
using System.IO.Compression;
using System.Text;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal static class ChartArchive
{
    public static bool IsPackage(ReadOnlySpan<char> ext) =>
        ext.Equals(".osz", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".mcz", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".qp", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".smzip", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".zip", StringComparison.OrdinalIgnoreCase) || PackedCharts.Supports(ext);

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
        if (file.Container == null) return OpenFile(input, file.Path, token);
        using var outer = OpenFile(input, file.Path, token);
        var member = outer.GetEntry(file.Container) ?? throw new InvalidDataException("issue.archive.nested_missing");
        return OpenInner(member, file.Path, token);
    }

    private static ZipArchive OpenFile(Stream input, string path, CancellationToken token)
    {
        if (PackedCharts.Supports(Path.GetExtension(path)) || ArchiveVolumes.HasParts(path))
            return PackedChartCache.Open(path, null, token);
        var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        try
        {
            if (Encrypted(zip))
            {
                zip.Dispose();
                return PackedChartCache.Open(path, null, token);
            }
            if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                LegacyEncoding(zip) is not { } encoding) return zip;
            zip.Dispose();
            input.Position = 0;
            return new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true, encoding);
        }
        catch { zip.Dispose(); throw; }
    }

    private static bool Encrypted(ZipArchive archive)
    {
        if (archive.Entries.Count > 100_000) throw new InvalidDataException("issue.archive.entries");
        return archive.Entries.Any(entry => entry.IsEncrypted);
    }

    // Only reconsider unflagged names in a legacy package that failed UTF-8
    // decoding. ZipArchive still respects explicit UTF-8 flags on individual entries.
    private static Encoding? LegacyEncoding(ZipArchive zip)
    {
        if (zip.Entries.Count > 100_000) throw new InvalidDataException("issue.archive.entries");
        bool invalid = false, bms = false, ojn = false;
        foreach (var entry in zip.Entries)
        {
            invalid |= entry.FullName.Contains('\uFFFD');
            var extension = Path.GetExtension(entry.FullName.AsSpan());
            bms |= ChartReader.IsBms(extension);
            ojn |= ChartReader.IsOjn(extension);
            if (invalid && bms) return CodePagesEncodingProvider.Instance.GetEncoding(932);
        }
        return invalid && ojn ? CodePagesEncodingProvider.Instance.GetEncoding(949) : null;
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

    private static ZipArchive OpenInner(ZipArchiveEntry member, string path, CancellationToken token)
    {
        if (PackedCharts.Supports(Path.GetExtension(member.Name)))
            return PackedChartCache.Open(path, member, token);
        var archive = OpenZipMember(member, token);
        try
        {
            if (!Encrypted(archive)) return archive;
        }
        catch { archive.Dispose(); throw; }
        archive.Dispose();
        return PackedChartCache.Open(path, member, token);
    }

    private static ZipArchive OpenZipMember(ZipArchiveEntry member, CancellationToken token)
    {
        if (member.Length > 64 * 1024 * 1024)
        {
            var file = PackedChartCache.CopyInner(member, token);
            try
            {
                Encoding? legacy = null;
                if (member.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using var directory = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
                    legacy = LegacyEncoding(directory);
                    file.Position = 0;
                }
                return new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: false, legacy);
            }
            catch { file.Dispose(); throw; }
        }
        if (member.Length <= 0)
            throw new InvalidDataException("issue.archive.nested_size");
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
            if (source.ReadByte() != -1) throw new InvalidDataException("issue.archive.nested_length");
            Encoding? encoding = null;
            if (member.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                // Probe the directory with a borrowed view, keeping the pooled buffer owned by the returned ZIP.
                using var directory = new ZipArchive(new MemoryStream(bytes, 0, length, writable: false));
                encoding = LegacyEncoding(directory);
            }
            return new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: false, encoding);
        }
        catch { buffer.Dispose(); throw; }
    }

    public static void Read(FileInfo package, ChartIndexer index, ScanBuilder scan, CancellationToken token)
    {
        try
        {
            if (!ArchiveVolumes.HasParts(package.FullName) && index.ReusePackage(package)) return;
            using var input = package.OpenRead();
            Span<byte> prefixBytes = stackalloc byte[5];
            if (input.Read(prefixBytes) == 5 && prefixBytes.SequenceEqual("HTTP/"u8))
            {
                scan.Skip(new(package.FullName));
                return;
            }
            input.Position = 0;
            using var zip = OpenFile(input, package.FullName, token);
            long charts = 128L << 20;
            int members = 100_000;
            IndexArchive(zip, package, null, index, scan, token, ref charts, ref members);
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            if (e is IOException) scan.Incomplete(package.FullName, Runtime.FailureReason.Describe(e));
            else scan.Warning(new(package.FullName), Runtime.FailureReason.Describe(e));
        }
    }

    private static void IndexArchive(ZipArchive zip, FileInfo package, string? nested, ChartIndexer index,
        ScanBuilder scan, CancellationToken token, ref long chartBudget, ref int memberBudget)
    {
        LibraryFile FileFor(string entry) => new(package.FullName, entry) { Container = nested };
        string format = Path.GetExtension(nested ?? ArchiveVolumes.LogicalName(package.Name)).ToLowerInvariant();
        var source = format == ".osz" ? ChartSource.Osz : ChartSource.Archive;
        var members = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var tracks = new Dictionary<string, LibraryFile?>(StringComparer.OrdinalIgnoreCase);
        if ((memberBudget -= zip.Entries.Count) < 0) throw new InvalidDataException("issue.archive.entries");
        foreach (var member in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (member.Name.Length == 0) continue;
            if (LibraryPaths.RelativeName(member.FullName) is not { } name || !members.TryAdd(name, member))
                scan.Warning(FileFor(member.FullName), "issue.archive.member");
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
            if (nested == null && (format == ".zip" || PackedCharts.Supports(format)) && IsPackage(extension))
            {
                if (member.Length > packageBudget) throw new InvalidDataException("issue.archive.pack_size");
                packageBudget -= member.Length;
                try
                {
                    using var inner = OpenInner(member, package.FullName, token);
                    IndexArchive(inner, package, member.FullName, index, scan, token, ref chartBudget, ref memberBudget);
                }
                catch (Exception ex) when (ScanBuilder.FileError(ex) && chartBudget >= 0 && memberBudget >= 0)
                {
                    scan.Warning(FileFor(member.FullName), Runtime.FailureReason.Describe(ex));
                }
                continue;
            }
            if (!Contains(format, extension)) continue;
            if (member.Length > ChartIndexer.MaxChartBytes)
            {
                scan.Warning(FileFor(member.FullName), "issue.archive.limit");
                continue;
            }
            if ((chartBudget -= member.Length) < 0) throw new InvalidDataException("issue.archive.chart_size");
            string prefix = Folder(name);
            index.ReadChart(source, FileFor(member.FullName), package, extension, member,
                asset => members.TryGetValue(prefix + asset, out var entry) ? FileFor(entry.FullName) : null,
                () => tracks.GetValueOrDefault(prefix));
        }
    }
}
