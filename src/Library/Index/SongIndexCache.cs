using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace YokkoNeko.Library.Index;

// Rebuildable full snapshot and at most one digest-bound update per root.
internal static class SongIndexCache
{
    internal const int MaxBytes = 192 * 1024 * 1024;
    private const int BufferSize = 65536;
    private static ReadOnlySpan<byte> Format => "YOKKO\0\x08\0"u8;
    private static ReadOnlySpan<byte> UpdateFormat => "YKDIFF\x01\0"u8;
    private static readonly object Commit = new();

    private static string Location(string directory, string root) => Path.Combine(directory, "index",
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root))) + ".ynlib");

    public static ScanResult? Read(string directory, string root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            string path = Location(directory, root);
            if (!File.Exists(path)) return null;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                BufferSize, FileOptions.SequentialScan);
            if (file.Length is <= 40 or > MaxBytes) return null;
            Span<byte> header = stackalloc byte[40];
            file.ReadExactly(header);
            bool legacy = header[..8].SequenceEqual("YOKKO\0\x03\0"u8);
            bool previous = header[..6].SequenceEqual("YOKKO\0"u8) && header[6] is >= 3 and <= 7 && header[7] == 0;
            if ((!previous && !header[..8].SequenceEqual(Format)) || !header[8..].SequenceEqual(Digest(file, token)))
                return null;
            file.Position = header.Length;
            using var reader = new IndexInput(file);
            var scan = IndexSnapshot.Read(reader, root, token, legacy);
            if (!previous && IndexBasis.Create(header[8..], scan) is { } basis)
            {
                var update = ReadUpdate(path + ".delta", root, basis, token);
                return (update ?? scan) with { CacheBasis = basis };
            }
            // Reuse known charts, but enumerate mixed ZIPs once for newly supported members.
            return previous && scan.Charts.Any(c => c.File.Entry != null &&
                c.File.Path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ? scan with { RefreshZipMembers = true } : scan;
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException)
        {
            return null;
        }
    }

    private static ScanResult? ReadUpdate(string path, string root, IndexBasis basis, CancellationToken token)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                BufferSize, FileOptions.SequentialScan);
            if (file.Length is <= 72 or > MaxBytes) return null;
            Span<byte> header = stackalloc byte[72];
            file.ReadExactly(header);
            if (!header[..8].SequenceEqual(UpdateFormat) || !header[40..].SequenceEqual(basis.Digest)) return null;
            file.Position = 40;
            if (!header[8..40].SequenceEqual(Digest(file, token))) return null;
            file.Position = 72;
            using var reader = new IndexInput(file);
            return IndexSnapshot.Read(reader, root, token, false, basis);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException)
        {
            return null;
        }
    }

    private static bool Matches(string path, IndexBasis basis)
    {
        if (!File.Exists(path)) return false;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        Span<byte> header = stackalloc byte[40];
        return file.ReadAtLeast(header, 40, false) == 40 && header[..8].SequenceEqual(Format) &&
            header[8..].SequenceEqual(basis.Digest);
    }

    public static IndexBasis? Save(string directory, string root, ScanResult result, CancellationToken token,
        IndexBasis? basis = null)
    {
        if (!result.IsComplete) return null;
        token.ThrowIfCancellationRequested();
        string path = Location(directory, root);
        // Standalone encrypted packages must request access again after a restart.
        // Keep other songs from a mixed folder available in the cold-start index.
        if (result.Charts.Any(c => c.File.Entry != null && PackedChartCache.IsProtected(c.File.Path)))
            result = WithoutProtected(result);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var references = basis?.References(result, token);
            byte[] digest;
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                BufferSize, FileOptions.SequentialScan))
            {
                file.Write(references == null ? Format : UpdateFormat);
                file.Position = 40;
                if (references != null) file.Write(basis!.Digest);
                using (var writer = new IndexOutput(file)) IndexSnapshot.Write(writer, root, result, token, references);
                if (file.Length > MaxBytes) return null;
                file.Position = 40;
                digest = Digest(file, token);
                file.Position = 8;
                file.Write(digest);
            }
            lock (Commit)
            {
                token.ThrowIfCancellationRequested();
                if (references == null)
                {
                    File.Move(temp, path, true);
                    File.Delete(path + ".delta");
                    return IndexBasis.Create(digest, result);
                }
                if (Matches(path, basis!))
                {
                    File.Move(temp, path + ".delta", true);
                    return basis;
                }
            }
            // Another writer compacted or removed the base during this scan.
            return Save(directory, root, result, token);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { /* Read-only profiles can still play. */ }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
        return null;
    }

    private static ScanResult WithoutProtected(ScanResult result)
    {
        var blocked = result.Charts.Where(c => c.File.Entry != null && PackedChartCache.IsProtected(c.File.Path))
            .ToHashSet(ReferenceEqualityComparer.Instance);
        return result with
        {
            Charts = result.Charts.Where(c => !blocked.Contains(c)).ToArray(),
            Sets = result.Sets.Where(s => !s.Difficulties.Any(blocked.Contains)).ToArray(),
            Collections = result.Collections.Where(c => !c.Charts.Any(blocked.Contains)).ToArray()
        };
    }

    private static byte[] Digest(Stream stream, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] bytes = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            int count;
            while ((count = stream.Read(bytes, 0, BufferSize)) > 0)
            {
                token.ThrowIfCancellationRequested();
                hash.AppendData(bytes, 0, count);
            }
            return hash.GetHashAndReset();
        }
        finally { ArrayPool<byte>.Shared.Return(bytes); }
    }
}
