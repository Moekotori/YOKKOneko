using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// Normalized vertical extent of the artwork, independent of the current lane
// width. Sample decoded RGBA once, before the CPU buffers are released.
internal readonly record struct SpriteRows(float Top, float Bottom, bool Black = false, bool Glow = false)
{
    private static readonly SpriteRows Full = new(0, 1);

    public Rect2 Crop(Rect2 box, bool flip) => new(box.Position.X, box.Position.Y + (flip ? 1 - Bottom : Top) * box.Size.Y,
        box.Size.X, (Bottom - Top) * box.Size.Y);

    public static SpriteRows Measure(Sprite? sprite, Dictionary<int, SkinPixels> images,
        Dictionary<int, SpriteRows> cache, uint? lane = null, bool hint = false)
    {
        // The built-in fallback is a solid key. Dynamic actors and atlases
        // reserve their whole cell, rather than jumping with an animation.
        if (sprite == null || sprite is not { Rotation: 0, Columns: 1, Rows: 1, Layers: null,
            Commands: null, Model: null, ScriptSlot: null, Quad: false } || sprite.Frames.Length > 32)
            return Full;
        float top = 1, bottom = 0;
        foreach (int id in sprite.Frames)
        {
            if (!cache.TryGetValue(id, out var rows))
            {
                if (!images.TryGetValue(id, out var pixels)) return Full;
                cache[id] = rows = Scan(pixels, lane.HasValue);
            }
            if (rows.Bottom <= rows.Top || hint && rows.Glow) continue;
            // A solid black lane mask over an already black lane is not a key.
            if (rows.Black && lane is { } rgba && rgba >> 8 == 0 && (rgba & 0xff) >= 176) continue;
            top = Math.Min(top, rows.Top);
            bottom = Math.Max(bottom, rows.Bottom);
        }
        if (bottom <= top) return default;
        return sprite.Flip ? new(1 - bottom, 1 - top) : new(top, bottom);
    }

    private static SpriteRows Scan(SkinPixels pixels, bool key)
    {
        int w = pixels.Width, h = pixels.Height;
        int stripHeight = pixels.Strips[0].Length / (w * 4);
        int step = (h + 511) / 512, columns = Math.Min(w, 24);
        int first = h, last = 0, firstDetail = h, lastDetail = 0;
        bool black = true, glow = h >= 16;
        int previousAlpha = 0;
        var end = pixels.Strips[^1].AsSpan(pixels.Strips[^1].Length - w * 4 + w / 2 * 4, 4);
        for (int y = 0; y < h; y += step)
        {
            var row = pixels.Strips[y / stripHeight].AsSpan(y % stripHeight * w * 4, w * 4);
            int visible = 0, light = 0, dark = 0, background = 0;
            int alpha = row[w / 2 * 4 + 3];
            // Smooth, translucent gradients are lighting. A sharp horizontal
            // stripe or a patterned hint still needs its full extent.
            glow &= alpha <= 160 && Math.Abs(alpha - previousAlpha) <= 16;
            previousAlpha = alpha;
            for (int i = 0; i < columns; i++)
            {
                int x = (2 * i + 1) * w / (2 * columns) * 4;
                if (glow && Math.Abs(row[x + 3] - alpha) > 8) glow = false;
                if (row[x + 3] < 36) continue;
                visible++;
                if (row[x] >= 244 && row[x + 1] >= 244 && row[x + 2] >= 244) light++;
                if (row[x] <= 22 && row[x + 1] <= 22 && row[x + 2] <= 22) dark++;
                if (key && end[3] >= 180 && Math.Abs(row[x + 3] - end[3]) < 24 &&
                    Math.Abs(row[x] - end[0]) < 8 && Math.Abs(row[x + 1] - end[1]) < 8 &&
                    Math.Abs(row[x + 2] - end[2]) < 8) background++;
            }
            if (visible == 0) continue;
            black &= dark == visible;
            first = Math.Min(first, y);
            last = y + step;
            // Some receptors include a solid extension of the lane below a
            // visible lip. If the whole key is a single colour, keep it.
            if (key && (light == columns || dark == columns || background == columns)) continue;
            firstDetail = Math.Min(firstDetail, y);
            lastDetail = y + step;
        }
        if (last == 0) return default;
        if (lastDetail > firstDetail)
        {
            if (first <= step && firstDetail - first > h / 12) first = firstDetail;
            if (last >= h - step && last - lastDetail > h / 12) last = lastDetail;
        }
        return new((float)Math.Max(0, first - step + 1) / h, (float)Math.Min(h, last) / h, black, glow);
    }
}
