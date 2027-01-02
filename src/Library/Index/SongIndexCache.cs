using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace YokkoNeko.Library.Index;

// Rebuildable, one file per selected root. A version change or a torn write can
// never publish a partial library. Scores and the source list live elsewhere.
internal static class SongIndexCache
{
    internal const int MaxBytes = 192 * 1024 * 1024;
    private const int BufferSize = 65536;
    private static ReadOnlySpan<byte> Format => "YOKKO\0\x07\0"u8;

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
            bool beforeOjn = legacy || header[..8].SequenceEqual("YOKKO\0\x04\0"u8) ||
                header[..8].SequenceEqual("YOKKO\0\x05\0"u8) || header[..8].SequenceEqual("YOKKO\0\x06\0"u8);
            if ((!beforeOjn && !header[..8].SequenceEqual(Format)) || !header[8..].SequenceEqual(Digest(file, token)))
                return null;
            file.Position = header.Length;
            using var reader = new IndexInput(file);
            var scan = IndexSnapshot.Read(reader, root, token, legacy);
            // Reuse known charts, but enumerate mixed ZIPs once for newly supported members.
            return beforeOjn && scan.Charts.Any(c => c.File.Entry != null &&
                c.File.Path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ? scan with { RefreshZipMembers = true } : scan;
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException)
        {
            return null;
        }
    }

    public static void Save(string directory, string root, ScanResult result, CancellationToken token)
    {
        if (!result.IsComplete) return;
        token.ThrowIfCancellationRequested();
        string path = Location(directory, root);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                BufferSize, FileOptions.SequentialScan))
            {
                file.Write(Format);
                file.Position = 40;
                using (var writer = new IndexOutput(file)) IndexSnapshot.Write(writer, root, result, token);
                if (file.Length > MaxBytes) return;
                file.Position = 40;
                var digest = Digest(file, token);
                file.Position = 8;
                file.Write(digest);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { /* Read-only profiles can still play. */ }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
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
