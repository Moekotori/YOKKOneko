using YokkoNeko.Import;

namespace YokkoNeko.Library.Selection;

public static class SongArtwork
{
    public static byte[] Read(LibraryFile source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var input = File.OpenRead(source.Path);
        using var archive = ChartArchive.Open(input, source, token);
        var entry = archive?.GetEntry(source.Entry!);
        if (archive != null && entry == null) throw new InvalidDataException("Cover not found.");
        long size = entry?.Length ?? input.Length;
        if (size is <= 0 or > 16 * 1024 * 1024) throw new InvalidDataException("Invalid cover size.");
        using var member = entry?.Open();
        var buffer = new byte[size];
        for (int i = 0; i < size; i += 65536)
        {
            token.ThrowIfCancellationRequested();
            (member ?? input).ReadExactly(buffer.AsSpan(i, Math.Min(buffer.Length - i, 65536)));
        }
        var (w, h) = RasterHeader.Size(buffer);
        if (w is <= 0 or > 16384 || h is <= 0 or > 16384 || (long)w * h > 16L << 20)
            throw new InvalidDataException("Invalid cover dimensions.");
        return buffer;
    }
}
