using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Per-load texture table. Only the active theme's slices survive preparation.
internal sealed class BmsAtlas(string theme, Func<byte[], bool, SkinPixels> decode, CancellationToken token)
{
    public Dictionary<int, SkinPixels> Images { get; } = new();

    public SkinPixels Read(string name)
    {
        token.ThrowIfCancellationRequested();
        using var stream = typeof(BmsAtlas).Assembly.GetManifestResourceStream($"{theme}.{name}.png")
            ?? throw new InvalidDataException($"{theme} / {name}");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return decode(bytes, false);
    }

    public Sprite Add(SkinPixels pixels)
    {
        int id = Images.Count;
        Images.Add(id, pixels);
        return new([id]);
    }

    public static SkinPixels Slice(SkinPixels sheet, int x, int y, int w, int h)
    {
        if (sheet.Strips.Length != 1 || x + w > sheet.Width || y + h > sheet.Height)
            throw new InvalidDataException("BMS 图集尺寸错误。");
        var data = new byte[w * h * 4];
        for (int row = 0; row < h; row++)
            Buffer.BlockCopy(sheet.Strips[0], ((y + row) * sheet.Width + x) * 4, data, row * w * 4, w * 4);
        return new(w, h, [data]);
    }
}
