using static System.Buffers.Binary.BinaryPrimitives;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Some Photoshop Percy skins ship a single uncompressed little-endian RGBA strip under a PNG name.
internal readonly record struct LegacyTiff(int Width, int Height, int Offset, bool Premultiplied)
{
    public static bool Matches(ReadOnlySpan<byte> data) => data.StartsWith("II*\0"u8);

    public static LegacyTiff Read(ReadOnlySpan<byte> data)
    {
        static InvalidDataException Invalid() => new("不支持此 TIFF，请转换为 PNG 或单条带的 RGBA TIFF。");
        if (data.Length < 10) throw Invalid();
        int directory = ReadInt32LittleEndian(data[4..]);
        if (directory < 8 || directory > data.Length - 2) throw Invalid();
        int fields = ReadUInt16LittleEndian(data[directory..]);
        if (fields > 256 || data.Length - directory - 2 < fields * 12) throw Invalid();
        Span<int> tags = stackalloc int[339];
        tags.Clear();
        for (int i = 0; i < fields; i++)
        {
            var field = data[(directory + 2 + i * 12)..];
            int tag = ReadUInt16LittleEndian(field);
            if (tag >= tags.Length) continue;
            int type = ReadUInt16LittleEndian(field[2..]);
            int count = ReadInt32LittleEndian(field[4..]);
            int value = ReadInt32LittleEndian(field[8..]);
            if (tag == 258)
            {
                if (type != 3 || count != 4 || value < 0 || value > data.Length - 8 ||
                    ReadUInt64LittleEndian(data[value..]) != 0x0008000800080008) throw Invalid();
                tags[tag] = 8;
            }
            else if (count == 1 && type is 3 or 4)
                tags[tag] = type == 3 ? value & 65535 : value;
        }
        int width = tags[256], height = tags[257], offset = tags[273];
        if (width is <= 0 or > 4096 || height is <= 0 or > 131072 ||
            tags[258] != 8 || tags[259] != 1 || tags[262] != 2 || tags[277] != 4 ||
            tags[284] > 1 || tags[274] > 1 || offset < 8 || offset > data.Length ||
            tags[279] != 4L * width * height || tags[279] > data.Length - offset) throw Invalid();
        return new(width, height, offset, tags[338] == 1);
    }

    public SkinPixels Decode(byte[] data)
    {
        const int rows = 4096;
        var strips = new byte[(Height + rows - 1) / rows][];
        for (int y = 0; y < Height; y += rows)
        {
            var strip = data.AsSpan(Offset + y * Width * 4, Math.Min(rows, Height - y) * Width * 4).ToArray();
            if (Premultiplied)
                for (int i = 0; i < strip.Length; i += 4)
                {
                    int alpha = strip[i + 3];
                    if (alpha is 0 or 255) continue;
                    for (int c = 0; c < 3; c++)
                        strip[i + c] = (byte)Math.Min(255, (strip[i + c] * 255 + alpha / 2) / alpha);
                }
            strips[y / rows] = strip;
        }
        return new(Width, Height, strips);
    }
}
