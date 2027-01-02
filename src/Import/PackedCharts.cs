using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using SharpCompress.Archives;
using SharpCompress.Archives.Rar;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;
using SharpCompress.Readers.Rar;
using SharpCompress.Readers.Zip;
using SharpCompress.IO;
using ZipArchive = System.IO.Compression.ZipArchive;

namespace YokkoNeko.Import;

// Solid blocks must be decoded in archive order. Produce a seekable member
// directory once, without ever extracting an archive-controlled filesystem path.
public static class PackedCharts
{
    public static bool Supports(ReadOnlySpan<char> extension) =>
        extension.Equals(".rar", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".7z", StringComparison.OrdinalIgnoreCase);

    public static void ConvertToZip(IReadOnlyList<Stream> parts, string name, Stream output, string? password,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            var options = new ReaderOptions { LeaveStreamOpen = true, Password = password };
            bool seven = name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase);
            bool rar = name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase);
            // Native .z01 splits use disk-relative offsets. Read local records in
            // sequence, skipping the spanning marker (not a ZIP data descriptor).
            bool spanned = !rar && !seven && parts.Count > 1 && StartsWith(parts[0], "PK\x07\x08"u8);
            bool verifyRar = rar && password != null && StartsWith(parts[0], "Rar!\x1a\x07\0"u8);
            if (spanned) CheckZipDisk(parts[^1], parts.Count);
            // A byte-split .rar.001 has only one archive header, unlike .partN.rar.
            bool rawRar = rar && parts.Count > 1 && !StartsWith(parts[1], "Rar!\x1a\x07"u8);
            using var disks = spanned || rawRar
                ? new SourceStream(parts[0], i => i < parts.Count ? parts[i] : null, options) : null;
            if (spanned) disks!.Position = 4;
            using IArchive? archive = disks != null ? null : seven ? SevenZipArchive.OpenArchive(parts, options) :
                !rar ? SharpCompress.Archives.Zip.ZipArchive.OpenArchive(parts, options) :
                parts.Count > 1 ? RarArchive.OpenArchive(parts, options) : null;
            if (archive?.IsEncrypted == true && password == null)
                throw new InvalidDataException("issue.archive.encrypted");
            using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
            var buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                var copy = new MemberCopy(zip, buffer, password != null, verifyRar, token);
                if (archive != null && !seven && !archive.IsSolid)
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (!entry.IsComplete) throw new InvalidDataException("issue.archive.volume");
                        copy.Write(entry, entry.OpenEntryStream);
                    }
                }
                else
                {
                    using var reader = spanned ? ZipReader.OpenReader(disks!, options) :
                        archive?.ExtractAllEntries() ?? RarReader.OpenReader(disks ?? parts[0], options);
                    while (reader.MoveToNextEntry())
                    {
                        if (reader.Entry.IsSplitAfter && parts.Count == 1)
                            throw new InvalidDataException("issue.archive.volume");
                        copy.Write(reader.Entry, reader.OpenEntryStream);
                    }
                }
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }
        catch (SharpCompress.Common.CryptographicException e)
        {
            throw new InvalidDataException("issue.archive.encrypted", e);
        }
        catch (Exception e) when (e is MultipartStreamRequiredException or MultiVolumeExtractionException ||
            e is EndOfStreamException && parts.Count > 1)
        {
            throw new InvalidDataException("issue.archive.volume", e);
        }
        catch (Exception e) when (e is not (OperationCanceledException or IOException or InvalidDataException
            or OutOfMemoryException or UnauthorizedAccessException))
        {
            throw new InvalidDataException(password != null ? "issue.archive.encrypted" :
                parts.Count > 1 ? "issue.archive.volume" : "issue.archive.unreadable", e);
        }
    }

    // A missing last .zNN leaves a gap just before the central directory.
    // Compare the end record's disk number before asking for a password.
    private static void CheckZipDisk(Stream last, int count)
    {
        int length = (int)Math.Min(last.Length, 22 + ushort.MaxValue);
        var tail = new byte[length];
        last.Position = last.Length - length;
        last.ReadExactly(tail);
        last.Position = 0;
        for (int i = length - 22; i >= 0; i--)
        {
            if (!tail.AsSpan(i, 4).SequenceEqual("PK\x05\x06"u8) ||
                BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(i + 20)) != length - i - 22) continue;
            int disk = BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(i + 4));
            if (disk == count - 1 || disk == ushort.MaxValue) return;
            break;
        }
        throw new InvalidDataException("issue.archive.volume");
    }

    private static bool StartsWith(Stream stream, ReadOnlySpan<byte> signature)
    {
        if (stream.Length < signature.Length) return false;
        Span<byte> prefix = stackalloc byte[signature.Length];
        stream.ReadExactly(prefix);
        stream.Position = 0;
        return prefix.SequenceEqual(signature);
    }

    private sealed class MemberCopy(ZipArchive zip, byte[] buffer, bool unlocked, bool verifyRar, CancellationToken token)
    {
        private long budget = 8L << 30;
        private int remaining = 100_000;

        public void Write(IEntry entry, Func<Stream> open)
        {
            token.ThrowIfCancellationRequested();
            if (--remaining < 0) throw new InvalidDataException("issue.archive.entries");
            if (entry.IsEncrypted && !unlocked) throw new InvalidDataException("issue.archive.encrypted");
            if (entry.IsDirectory) return;
            if (entry.Size < 0 || entry.Size > budget) throw new InvalidDataException("issue.archive.expanded");
            budget -= entry.Size;
            string? path = entry.Key?.Replace('\\', '/');
            if (string.IsNullOrEmpty(path) || path.Length > 4096 || entry.LinkTarget != null)
                throw new InvalidDataException("issue.archive.member");
            using var source = open();
            var member = zip.CreateEntry(path, CompressionLevel.NoCompression);
            using var destination = member.Open();
            long left = entry.Size;
            while (left > 0)
            {
                token.ThrowIfCancellationRequested();
                int length = (int)Math.Min(buffer.Length, left);
                source.ReadExactly(buffer.AsSpan(0, length));
                destination.Write(buffer, 0, length);
                left -= length;
            }
            if (source.ReadByte() != -1) throw new InvalidDataException("issue.archive.nested_length");
            // Legacy stored RAR members can return the expected number of bytes
            // even with a wrong password. Compare the CRC computed by ZipArchive.
            if (verifyRar && entry.IsEncrypted)
            {
                destination.Dispose();
                if (member.Crc32 != (uint)entry.Crc) throw new InvalidDataException("issue.archive.encrypted");
            }
        }
    }
}
