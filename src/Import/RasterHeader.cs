using static System.Buffers.Binary.BinaryPrimitives;

namespace YokkoNeko.Import;

// Read dimensions before allocating a native decoder for untrusted artwork.
public static class RasterHeader
{
    public static (int Width, int Height) Size(ReadOnlySpan<byte> d, bool allowGif = false)
    {
        if (allowGif && d.Length >= 13 && (d.StartsWith("GIF87a"u8) || d.StartsWith("GIF89a"u8)))
            return (ReadUInt16LittleEndian(d[6..]), ReadUInt16LittleEndian(d[8..]));
        if (d.Length >= 24 && ReadUInt64BigEndian(d) == 0x89504e470d0a1a0a && d[12..16].SequenceEqual("IHDR"u8))
            return (ReadInt32BigEndian(d[16..]), ReadInt32BigEndian(d[20..]));
        if (d.Length >= 54 && d.StartsWith("BM"u8) && ReadUInt32LittleEndian(d[14..]) >= 40)
        {
            int height = ReadInt32LittleEndian(d[22..]);
            if (height != int.MinValue) return (ReadInt32LittleEndian(d[18..]), Math.Abs(height));
        }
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
        throw new InvalidDataException("issue.image.format");
    }
}
