using System;
using Godot;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// A repeated texture samples across its edges with linear filtering. Only use
// it when wrapping both axes gives the same border pixels as clamping.
internal static class HoldTiles
{
    public static bool Seamless(SkinPixels pixels)
    {
        int stride = pixels.Width * 4;
        ReadOnlySpan<byte> data = pixels.Strips[0];
        if (!data[..stride].SequenceEqual(data[^stride..])) return false;
        for (int row = 0; row < data.Length; row += stride)
            if (!data.Slice(row, 4).SequenceEqual(data.Slice(row + stride - 4, 4))) return false;
        return true;
    }

    public static void Draw(CanvasItem canvas, Texture2D texture, Rect2 rect, float tile, float phase, bool flip,
        int width, int height, Color tint)
    {
        // Stay in texture pixels for the tiled command. Draw clipped fragments
        // separately to keep the same UV clamping at both ends of the hold.
        var origin = new Vector2(rect.Position.X, flip ? rect.End.Y : rect.Position.Y);
        canvas.DrawSetTransform(origin, 0, new(rect.Size.X / width, (flip ? -tile : tile) / height));
        float start = phase == 0 ? 0 : tile - phase;
        float leading = start / tile * height;
        if (leading > 0)
            canvas.DrawTextureRectRegion(texture, new(0, 0, width, leading), new(0, height - leading, width, leading), tint);
        float repeats = MathF.Floor((rect.Size.Y - start) / tile);
        float span = repeats * height;
        canvas.DrawTextureRect(texture, new(0, leading, width, span), true, tint);
        float trailing = (rect.Size.Y - start - repeats * tile) / tile * height;
        if (trailing > 0)
            canvas.DrawTextureRectRegion(texture, new(0, leading + span, width, trailing), new(0, 0, width, trailing), tint);
        canvas.DrawSetTransform(Vector2.Zero);
    }
}
