using YokkoNeko.Core;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Per-load texture table. Only the active theme's slices survive preparation.
internal sealed class BmsAtlas(string theme, Func<byte[], SkinPixels> decode, CancellationToken token)
{
    public Dictionary<int, SkinPixels> Images { get; } = new();

    public SkinPixels Read(string name)
    {
        token.ThrowIfCancellationRequested();
        using var stream = typeof(BmsAtlas).Assembly.GetManifestResourceStream($"{theme}.{name}.png")
            ?? throw new InvalidDataException(Issue.With("issue.skin.atlas_missing", $"{theme} / {name}"));
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return decode(bytes);
    }

    public Sprite Add(SkinPixels pixels)
    {
        int id = Images.Count;
        Images.Add(id, pixels);
        return new([id]);
    }

    public static SkinPixels Slice(SkinPixels sheet, int x, int y, int w, int h)
    {
        if (sheet.Strips.Length == 0 || x < 0 || y < 0 || w <= 0 || h <= 0 ||
            w > sheet.Width - x || h > sheet.Height - y)
            throw new InvalidDataException("issue.skin.atlas");
        var data = new byte[w * h * 4];
        int first = 0;
        foreach (var strip in sheet.Strips)
        {
            int end = first + strip.Length / (sheet.Width * 4);
            for (int row = Math.Max(first, y); row < Math.Min(end, y + h); row++)
                Buffer.BlockCopy(strip, ((row - first) * sheet.Width + x) * 4, data, (row - y) * w * 4, w * 4);
            first = end;
            if (first >= y + h) break;
        }
        if (first < y + h) throw new InvalidDataException("issue.skin.atlas");
        return new(w, h, [data]);
    }
}
