using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

internal static class SkinDigits
{
    // Measure before drawing, so an incomplete font falls back to one intact native label.
    public static bool Draw(CanvasItem canvas, SkinTextures textures, DigitFont font, string text,
        float anchor, float center, float scale, bool right, double time)
    {
        if (text.Length == 0) return false;
        float width = 0, height = 0;
        float overlap = font.Overlap / 1.6f;
        foreach (char c in text)
        {
            int index = DigitFont.Characters.IndexOf(c);
            if (index < 0 || font.Glyphs[index] is not { } glyph) return false;
            width += Math.Max(0, textures.LegacyWidth(glyph) - overlap);
            height = Math.Max(height, textures.LegacyHeight(glyph));
        }
        width += overlap;
        if (height > 0) scale = Math.Min(scale, 80 * scale / height);
        float x = anchor - width * scale * (right ? 1 : .5f);
        foreach (char c in text)
        {
            var glyph = font.Glyphs[DigitFont.Characters.IndexOf(c)]!;
            float w = textures.LegacyWidth(glyph), h = textures.LegacyHeight(glyph);
            textures.Draw(canvas, glyph, new Rect2(x, center - h * scale / 2, w * scale, h * scale), time);
            x += Math.Max(0, w - overlap) * scale;
        }
        return true;
    }
}
