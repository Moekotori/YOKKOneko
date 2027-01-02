using System.Buffers;
using YokkoNeko.Import;

namespace YokkoNeko.Library.Selection;

public static class SongArtwork
{
    // At most two concurrent cover decoders. Don't retain exceptionally large files.
    private static readonly ArrayPool<byte> Buffers = ArrayPool<byte>.Create(2 * 1024 * 1024, 2);
    public delegate T Decoder<T>(ReadOnlySpan<byte> data);

    public static byte[] Read(LibraryFile source, CancellationToken token) =>
        Read(source, token, static data => data.ToArray());

    public static T Read<T>(LibraryFile source, CancellationToken token, Decoder<T> decode,
        Decoder<T>? decodeScaledJpeg = null)
    {
        token.ThrowIfCancellationRequested();
        using var input = File.OpenRead(source.Path);
        using var archive = ChartArchive.Open(input, source, token);
        var entry = archive?.GetEntry(source.Entry!);
        if (archive != null && entry == null) throw new InvalidDataException("issue.image.missing");
        long size = entry?.Length ?? input.Length;
        if (size is <= 0 or > 16 * 1024 * 1024) throw new InvalidDataException("issue.image.size");
        using var member = entry?.Open();
        var buffer = Buffers.Rent((int)size);
        try
        {
            var bytes = buffer.AsSpan(0, (int)size);
            for (int i = 0; i < bytes.Length; i += 65536)
            {
                token.ThrowIfCancellationRequested();
                (member ?? input).ReadExactly(bytes.Slice(i, Math.Min(bytes.Length - i, 65536)));
            }
            token.ThrowIfCancellationRequested();
            ReadOnlySpan<byte> data = ChartReader.IsOjn(Path.GetExtension(source.Entry ?? source.Path))
                ? ChartReader.OjnCover(bytes) : bytes;
            var (w, h) = RasterHeader.Size(data);
            if (w is <= 0 or > 16384 || h is <= 0 or > 16384 || (long)w * h > 32L << 20)
                throw new InvalidDataException("issue.image.dimensions");
            if ((long)w * h <= 16L << 20) return decode(data);
            // Only a decoder that downsamples during JPEG decoding may cross the normal pixel budget.
            if (decodeScaledJpeg != null && data[0] == 0xff) return decodeScaledJpeg(data);
            throw new InvalidDataException("issue.image.dimensions");
        }
        finally { Buffers.Return(buffer); }
    }
}
