using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// The same metrics drive editor handles, the score's hit area and the live
// glyph positions. Variable-length counters retain the skin's text alignment.
internal readonly record struct SkinDigits(DigitFont? Font, Vector2 Anchor, float Scale, bool Right,
    float MaxHeight = float.PositiveInfinity)
{
    private Rect2 Measure(SkinTextures textures, string text, out float scale)
    {
        scale = Scale;
        if (Font == null || text.Length == 0) return default;
        float width = 0, height = 0, overlap = Font.Overlap / 1.6f;
        foreach (char c in text)
        {
            int index = DigitFont.Characters.IndexOf(c);
            if ((uint)index >= Font.Glyphs.Length || Font.Glyphs[index] is not { } glyph) return default;
            float w = textures.LegacyWidth(glyph), h = textures.LegacyHeight(glyph);
            // A legacy score-percent can be a screen-wide mask. It cannot be
            // laid out as a glyph without pushing all the digits off screen.
            if (c == '%' && w > 8 * Math.Max(height, h)) return default;
            width += Math.Max(0, w - overlap);
            height = Math.Max(height, h);
        }
        width += overlap;
        if (height > 0) scale = Math.Min(scale, Math.Min(MaxHeight, 80 * scale) / height);
        return new(Anchor.X - width * scale * (Right ? 1 : .5f), Anchor.Y - height * scale / 2,
            width * scale, height * scale);
    }

    public void Arrange(SkinTextures textures, HudWidget item, string sample)
    {
        if (Font == null || Font.Glyphs.Length < 10) return;
        for (int i = 0; i < 10; i++)
            if (Font.Glyphs[i] == null) return;
        item.UseArtwork(Measure(textures, sample, out _));
    }

    public void Draw(CanvasItem canvas, SkinTextures textures, string text, double time, HudWidget? item)
    {
        if (Font == null || item is { AnyArtwork: false }) return;
        var bounds = Measure(textures, text, out float scale);
        if (!bounds.HasArea()) return;
        if (item == null) DrawRun(canvas, textures, text, time, null, bounds.Position.X, scale);
        else foreach (var target in item.Placements)
            if (target.Enabled && target.Artwork)
                DrawRun(canvas, textures, text, time, target, bounds.Position.X, scale);
    }

    private void DrawRun(CanvasItem canvas, SkinTextures textures, string text, double time, HudWidget? item, float x, float scale)
    {
        foreach (char c in text)
        {
            var glyph = Font!.Glyphs[DigitFont.Characters.IndexOf(c)]!;
            float w = textures.LegacyWidth(glyph), h = textures.LegacyHeight(glyph);
            var box = new Rect2(x, Anchor.Y - h * scale / 2, w * scale, h * scale);
            textures.Draw(canvas, glyph, item?.Map(box) ?? box, time, tint: item?.Tint);
            x += Math.Max(0, w - Font!.Overlap / 1.6f) * scale;
        }
    }
}
