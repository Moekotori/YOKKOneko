using static System.Buffers.Binary.BinaryPrimitives;

namespace YokkoNeko.Library.Skins;

internal static class SkinImageHeader
{
    // Reject oversized images before handing compressed data to the native decoder.
    public static long PixelCount(ReadOnlySpan<byte> data)
    {
        var (width, height) = Size(data);
        long pixels = (long)width * height;
        if (width is <= 0 or > 32768 || height is <= 0 or > 131072 || pixels > 16L << 20)
            throw new InvalidDataException("单张皮肤图片尺寸超出限制。");
        return pixels;
    }

    private static (int, int) Size(ReadOnlySpan<byte> d)
    {
        if (LegacyTiff.Matches(d))
        {
            var tiff = LegacyTiff.Read(d);
            return (tiff.Width, tiff.Height);
        }
        if (d.Length >= 24 && ReadUInt64BigEndian(d) == 0x89504e470d0a1a0a && d[12..16].SequenceEqual("IHDR"u8))
            return (ReadInt32BigEndian(d[16..]), ReadInt32BigEndian(d[20..]));
        if (d.Length >= 30 && d.StartsWith("RIFF"u8) && d[8..15].SequenceEqual("WEBPVP8"u8))
        {
            if (d[15] == 'X') return ((ReadInt32LittleEndian(d[24..]) & 0xffffff) + 1,
                (ReadInt32LittleEndian(d[26..]) >> 8 & 0xffffff) + 1);
            if (d[15] == 'L') return ((ReadInt32LittleEndian(d[21..]) & 0x3fff) + 1,
                (ReadInt32LittleEndian(d[21..]) >> 14 & 0x3fff) + 1);
            if (d[15] == ' ') return (ReadUInt16LittleEndian(d[26..]) & 0x3fff, ReadUInt16LittleEndian(d[28..]) & 0x3fff);
        }
        if (d.Length >= 2 && ReadUInt16BigEndian(d) == 0xffd8)
        {
            for (int i = 2; i + 9 <= d.Length && d[i] == 0xff;)
            {
                if (d[i + 1] == 0xff) { i++; continue; }
                if (d[i + 1] is 0xc0 or 0xc1 or 0xc2)
                    return (ReadUInt16BigEndian(d[(i + 7)..]), ReadUInt16BigEndian(d[(i + 5)..]));
                if (d[i + 1] == 0xda) break;
                i += 2 + ReadUInt16BigEndian(d[(i + 2)..]);
            }
        }
        throw new InvalidDataException("皮肤图片损坏或格式不支持，请使用 PNG、JPEG 或 WebP。");
    }
}
