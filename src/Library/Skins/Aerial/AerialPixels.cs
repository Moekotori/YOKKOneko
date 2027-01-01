using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Shape the atlas once on the preparation worker. The vertical rows of the
// active ribbon are separate animation frames, so only shade across its width.
internal static class AerialPixels
{
    public static SkinPixels Cap(SkinPixels image, bool release, bool scratch)
    {
        var bytes = image.Strips[0];
        int w = image.Width, h = image.Height;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 4;
            float edge = Math.Min(x, w - x - 1);
            float dx = Math.Max(0, 3.5f - edge), dy = Math.Max(0, 3.5f - Math.Min(y, h - y - 1));
            bytes[i + 3] = (byte)(bytes[i + 3] * Math.Clamp(4.5f - MathF.Sqrt(dx * dx + dy * dy), 0, 1));
            // A fine polish on the top edge, twin notches for scratches and a
            // dark centre line for tails that require an explicit release.
            float polish = y == 0 ? .85f : .44f - .4f * y / h;
            if (scratch && edge is 10 or 14 && y > 2 && y < h - 3) polish = .85f;
            float shade = y >= h - 2 ? .78f : 1;
            if (release && edge > 5 && Math.Abs(y - h / 2) <= 1) shade = .46f;
            for (int c = i; c < i + 3; c++)
                bytes[c] = (byte)((bytes[c] + (255 - bytes[c]) * polish) * shade);
        }
        return image;
    }

    public static SkinPixels Ribbon(SkinPixels image, bool active, bool hell)
    {
        var bytes = image.Strips[0];
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int x = i / 4 % image.Width;
            int edge = Math.Min(x, image.Width - 1 - x);
            float opacity = edge switch
            {
                < 4 => 0, < 6 => .98f, _ => active ? .78f : .48f
            };
            if (hell && edge is 9 or 10) opacity = 1;
            bytes[i + 3] = (byte)(bytes[i + 3] * opacity);
        }
        return image;
    }

    public static SkinPixels Halo() => Mask(96, 96, (x, y) =>
        MathF.Pow(Math.Max(0, 1 - MathF.Sqrt(x * x + y * y)), 2));
    public static SkinPixels Star() => Mask(96, 96, (x, y) =>
        (1 - MathF.Sqrt(Math.Abs(x)) - MathF.Sqrt(Math.Abs(y))) * 28);
    public static SkinPixels Fade() => Mask(4, 128, (_, y) => (1 - y) * (1 - y) * .25f);

    private static SkinPixels Mask(int w, int h, Func<float, float, float> alpha)
    {
        var pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 4;
            pixels[i] = pixels[i + 1] = pixels[i + 2] = 255;
            pixels[i + 3] = (byte)(255 * Math.Clamp(alpha((2f * x + 1) / w - 1, (2f * y + 1) / h - 1), 0, 1));
        }
        return new(w, h, [pixels]);
    }
}
