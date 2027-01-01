namespace YokkoNeko.Library.Skins;

internal static class SkinImageHeader
{
    // Reject oversized images before handing compressed data to the native decoder.
    public static long PixelCount(ReadOnlySpan<byte> data)
    {
        var (width, height) = Size(data);
        long pixels = (long)width * height;
        if (width is <= 0 or > 32768 || height is <= 0 or > 131072 || pixels > 16L << 20)
            throw new InvalidDataException("issue.skin.image_size");
        return pixels;
    }

    private static (int, int) Size(ReadOnlySpan<byte> d)
    {
        if (LegacyTiff.Matches(d))
        {
            var tiff = LegacyTiff.Read(d);
            return (tiff.Width, tiff.Height);
        }
        return Import.RasterHeader.Size(d);
    }
}
