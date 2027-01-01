using System.Buffers.Binary;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

public sealed record BgaGif(int Width, int Height, byte[][] Rgba, BgaFrameTimes Timing)
{
    // Decode once before play. Over-budget animations keep their first frame.
    public static BgaGif Decode(ReadOnlySpan<byte> data, int pixelBudget, CancellationToken token)
    {
        if (data.Length < 13 || data.Length > 16 << 20 ||
            !(data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))) throw Invalid();
        int width = Word(data[6..]), height = Word(data[8..]), background = data[11];
        if (width == 0 || height == 0 || (long)width * height > Math.Min(pixelBudget, 16 << 20)) throw Invalid();
        int pixels = width * height;
        int limit = Math.Min(1024, pixelBudget / pixels);
        int packed = data[10];
        data = data[13..];
        var global = Palette(ref data, packed);
        var frames = new List<byte[]>();
        var ends = new List<int>();
        var canvas = new byte[pixels * 4];
        var indices = new byte[pixels];
        var decoder = new GifLzw();
        int disposal = 0, delay = 0, transparent = -1, elapsed = 0, plays = 1;
        while (!data.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            int type = Read(ref data, 1)[0];
            if (type == 0x3b) break;
            if (type == 0x21)
            {
                int label = Read(ref data, 1)[0];
                var block = Block(ref data);
                if (block.IsEmpty) continue;
                if (label == 0xf9 && block.Length == 4)
                {
                    disposal = (block[0] >> 2) & 7;
                    transparent = (block[0] & 1) != 0 ? block[3] : -1;
                    delay = Word(block[1..]) * 10;
                }
                bool loop = label == 0xff &&
                    (block.SequenceEqual("NETSCAPE2.0"u8) || block.SequenceEqual("ANIMEXTS1.0"u8));
                while (!(block = Block(ref data)).IsEmpty)
                    if (loop && block.Length == 3 && block[0] == 1)
                        plays = Word(block[1..]) is > 0 and var repeats ? repeats + 1 : 0;
                continue;
            }
            if (type != 0x2c) throw Invalid();
            if (frames.Count >= limit)
                return new(width, height, [frames[0]], new([ends[0]], 1));
            var descriptor = Read(ref data, 9);
            int x = Word(descriptor), y = Word(descriptor[2..]);
            int w = Word(descriptor[4..]), h = Word(descriptor[6..]);
            if (w == 0 || h == 0 || x + w > width || y + h > height) throw Invalid();
            var palette = Palette(ref data, descriptor[8]);
            if (palette.IsEmpty) palette = global;
            if (palette.IsEmpty) throw Invalid();
            decoder.Decode(ref data, indices.AsSpan(0, w * h), token);
            if (frames.Count == 0 && transparent < 0) Fill(canvas, global, background);
            var frame = (byte[])canvas.Clone();
            bool interlaced = (descriptor[8] & 64) != 0;
            int pos = 0;
            for (int pass = 0; pass < (interlaced ? 4 : 1); pass++)
            {
                int start = pass switch { 1 => 4, 2 => 2, 3 => 1, _ => 0 };
                int step = !interlaced ? 1 : pass switch { 2 => 4, 3 => 2, _ => 8 };
                for (int line = start; line < h; line += step)
                {
                    if ((line & 63) == 0) token.ThrowIfCancellationRequested();
                    int dest = ((y + line) * width + x) * 4;
                    for (int col = 0; col < w; col++, dest += 4)
                    {
                        int index = indices[pos++];
                        if (index == transparent) continue;
                        int color = index * 3;
                        if (color + 2 >= palette.Length) throw Invalid();
                        frame[dest] = palette[color];
                        frame[dest + 1] = palette[color + 1];
                        frame[dest + 2] = palette[color + 2];
                        frame[dest + 3] = 255;
                    }
                }
            }
            frames.Add(frame);
            ends.Add(elapsed += delay == 0 ? 100 : delay);
            // 3 restores the previous canvas. 2 clears only the descriptor rectangle.
            if (disposal == 2)
            {
                for (int row = y; row < y + h; row++)
                    Fill(canvas.AsSpan((row * width + x) * 4, w * 4), global, transparent < 0 ? background : -1);
            }
            else if (disposal != 3) frame.CopyTo(canvas, 0);
            disposal = delay = 0;
            transparent = -1;
        }
        if (frames.Count == 0) throw Invalid();
        return new(width, height, frames.ToArray(), new(ends.ToArray(), plays));
    }

    private static void Fill(Span<byte> target, ReadOnlySpan<byte> palette, int index)
    {
        int color = index * 3;
        if (color < 0 || color + 2 >= palette.Length) { target.Clear(); return; }
        for (int i = 0; i < target.Length; i += 4)
        {
            target[i] = palette[color];
            target[i + 1] = palette[color + 1];
            target[i + 2] = palette[color + 2];
            target[i + 3] = 255;
        }
    }

    private static int Word(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt16LittleEndian(data);
    private static ReadOnlySpan<byte> Palette(ref ReadOnlySpan<byte> data, int flags) =>
        (flags & 128) == 0 ? default : Read(ref data, 6 << (flags & 7));

    private static ReadOnlySpan<byte> Block(ref ReadOnlySpan<byte> data)
    {
        int count = Read(ref data, 1)[0];
        return Read(ref data, count);
    }

    private static ReadOnlySpan<byte> Read(ref ReadOnlySpan<byte> data, int count)
    {
        if (data.Length < count) throw Invalid();
        var part = data[..count];
        data = data[count..];
        return part;
    }

    private static InvalidDataException Invalid() => new("issue.image.format");
}
