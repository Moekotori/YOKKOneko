using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Skins;

// Calculated during preparation, including for previously installed packages.
// No decoded buffers survive in these measurements when a preview shares the skin.
public sealed record ManiaDisplay(bool ModernMeter, ManiaDigits? Score, ManiaPanels? Panels, Sprite? SampleRating)
{
    public ManiaHoldPadding? HoldPadding { get; private init; }

    public static ManiaDisplay Measure(SkinMode mode, Dictionary<int, SkinPixels> images,
        string[]? names, CancellationToken token)
    {
        var hud = mode.Hud;
        bool modern = hud?.Marker is { Frames: [int marker, ..] } && names != null &&
            (uint)marker < names.Length && Path.GetFileName(names[marker])?.StartsWith(
                "scorebar-marker", StringComparison.OrdinalIgnoreCase) == true;
        var score = hud?.Score is { Glyphs.Length: >= 12 } font ? ManiaDigits.Measure(font, images, token) : null;
        var panels = score is { PercentEnd: >= 0 } && hud?.ScoreBar is { } bg
            ? ManiaPanels.Find(images[bg.Frames[0]], bg.HiDpi) : null;
        return new(modern, score, panels, Example(mode.Ratings, images))
        {
            HoldPadding = new(mode, images, token)
        };
    }

    // A fully padded canvas may contain only a dot for MAX. Prefer a readable
    // grade in the editor without changing the images selected during play.
    private static Sprite? Example(Sprite?[]? ratings, Dictionary<int, SkinPixels> images)
    {
        if (ratings == null) return null;
        foreach (var sprite in ratings)
        {
            if (sprite == null) continue;
            var image = images[sprite.Frames[0]];
            int stride = image.Width * 4, count = 0;
            int step = Math.Max(1, Math.Max(image.Width, image.Height) / 128);
            int threshold = sprite.HiDpi ? 128 : 32;
            foreach (var strip in image.Strips)
                for (int line = 0; line < strip.Length; line += stride * step)
                    for (int x = line + 3; x < line + stride; x += step * 4)
                        if (strip[x] >= 48 && (count += step * step) >= threshold) return sprite;
        }
        return null;
    }
}

// Heights are relative to the centre of each glyph, in 480-high skin units.
// A fixed cell keeps the counter stationary even when '1' is much narrower than '8'.
public sealed record ManiaDigits(float Cell, float MaxOverlap, float Top, float Height, float PercentEnd)
{
    public float LeftInset { get; private init; }
    public float RightInset { get; private init; }

    internal static ManiaDigits? Measure(DigitFont font, Dictionary<int, SkinPixels> images, CancellationToken token)
    {
        float cell = 0, ink = 0, top = float.MaxValue, bottom = float.MinValue;
        float leftExtent = 0, rightExtent = 0;
        for (int i = 0; i < 10; i++)
        {
            token.ThrowIfCancellationRequested();
            if (font.Glyphs[i] is not { } sprite) return null;
            var image = images[sprite.Frames[0]];
            float unit = sprite.HiDpi ? 3.2f : 1.6f;
            cell = Math.Max(cell, image.Width / unit);
            if (image.Width > 1024 || image.Height > 1024) return null;
            var data = image.Strips[0];
            int first = 3, last = data.Length - 1;
            while (first < data.Length && data[first] < 32) first += 4;
            while (last > first && data[last] < 32) last -= 4;
            if (first >= data.Length) continue;
            int left = image.Width, right = 0;
            for (int p = first; p <= last; p += 4)
            {
                if (data[p] < 64) continue;
                int x = p / 4 % image.Width;
                left = Math.Min(x, left);
                right = Math.Max(x + 1, right);
            }
            ink = Math.Max(ink, (right - left) / unit);
            // Align the whole digit set, so changing the last digit never shifts the score.
            leftExtent = Math.Max(leftExtent, (image.Width / 2f - left) / unit);
            rightExtent = Math.Max(rightExtent, (right - image.Width / 2f) / unit);
            top = Math.Min(top, (first / (image.Width * 4) - image.Height / 2f) / unit);
            bottom = Math.Max(bottom, (last / (image.Width * 4) + 1 - image.Height / 2f) / unit);
        }
        if (bottom <= top) return null;
        float end = font.Glyphs[11] is { } percent ? Percent(images[percent.Frames[0]]) : 0;
        return new(cell, Math.Max(0, cell - ink - .5f), top, bottom - top, end)
        {
            LeftInset = cell / 2 - leftExtent,
            RightInset = cell / 2 - rightExtent
        };
    }

    // Some skins pad '%' to screen width. Keep only an isolated leading glyph.
    // A transparent spacer has no symbol (0), an unbroken banner is unsafe (-1).
    private static float Percent(SkinPixels image)
    {
        if (image.Width <= image.Height * 8)
        {
            if (image.Width > 1024 || image.Height > 1024) return 1;
            for (int x = image.Width - 1; x >= 0; x--)
                for (int y = 0; y < image.Height; y++)
                    if (image.Strips[0][(y * image.Width + x) * 4 + 3] >= 32)
                        return (x + 1f) / image.Width;
            return 0;
        }
        if (image.Height > 512) return -1;
        int edge = 0;
        for (int x = 0; x < image.Height * 2; x++)
        {
            for (int y = 0; y < image.Height; y++)
            {
                if (image.Strips[0][(y * image.Width + x) * 4 + 3] < 32) continue;
                edge = x + 1;
                break;
            }
        }
        if (edge == 0) return 0;
        return edge > image.Height * 1.5f ? -1 : (edge + image.Height * .06f) / image.Width;
    }
}
