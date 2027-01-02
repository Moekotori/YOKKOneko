using System;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// The same metrics drive editor handles, the score's hit area and the live
// glyph positions. Variable-length counters retain the skin's text alignment.
internal readonly record struct SkinDigits(DigitFont? Font, Vector2 Anchor, float Scale, bool Right,
    float MaxHeight = float.PositiveInfinity, ManiaDigits? Metrics = null, float MaxWidth = float.PositiveInfinity)
{
    private readonly record struct Glyph(Sprite? Image, float Width, float Height, float Advance, float End = 1);

    private Glyph Lookup(SkinTextures textures, char c)
    {
        int index = DigitFont.Characters.IndexOf(c);
        if ((uint)index >= Font!.Glyphs.Length) return default;
        float end = c == '%' ? Metrics?.PercentEnd ?? 1 : 1;
        if (end < 0) return default;
        if (Font.Glyphs[index] is not { } glyph || end == 0)
        {
            if (Metrics == null || c is not ('.' or '%')) return default;
            float h = Metrics.Height, w = h * (c == '.' ? .32f : .94f);
            return new(null, w, h, w);
        }
        float width = textures.LegacyWidth(glyph) * end;
        float height = textures.LegacyHeight(glyph);
        if (c == '%' && width > 8 * height) return default;
        return new(glyph, width, height, index < 10 ? Metrics?.Cell ?? width : width, end);
    }

    private float Spacing(Glyph a, Glyph b)
    {
        if (a.Image == null || b.Image == null) return 0;
        float overlap = Font!.Overlap / 1.6f;
        if (Metrics != null) overlap = Math.Min(overlap, Metrics.MaxOverlap);
        return Math.Min(overlap, Math.Min(a.Advance, b.Advance));
    }

    private Rect2 Measure(SkinTextures textures, string text, out float scale)
    {
        scale = Scale;
        if (Font == null || text.Length == 0) return default;
        float width = 0, height = 0;
        Glyph previous = default;
        foreach (char c in text)
        {
            var glyph = Lookup(textures, c);
            if (glyph.Advance <= 0) return default;
            width += glyph.Advance - Spacing(previous, glyph);
            height = Math.Max(height, glyph.Height);
            previous = glyph;
        }
        if (Metrics != null)
        {
            width -= Metrics.LeftInset;
            if (text[^1] != '%') width -= Metrics.RightInset;
            if (width <= 0) return default;
            // Keep a readable size for fonts with extensive vertical padding.
            height = Metrics.Height;
            scale = Math.Min(Scale * 1.45f, MaxHeight / height);
            scale = Math.Min(scale, MaxWidth / width);
        }
        else if (height > 0) scale = Math.Min(scale, Math.Min(MaxHeight, 80 * scale) / height);
        return new(Anchor.X - width * scale * (Right ? 1 : .5f), Anchor.Y - height * scale / 2,
            width * scale, height * scale);
    }

    public float Width(SkinTextures textures, string text) => Measure(textures, text, out _).Size.X;

    public void Arrange(SkinTextures textures, HudWidget item, string sample)
    {
        if (Font == null || Font.Glyphs.Length < 10) return;
        for (int i = 0; i < 10; i++)
            if (Font.Glyphs[i] == null) return;
        item.UseArtwork(Measure(textures, sample, out _));
    }

    public void Draw(CanvasItem canvas, SkinTextures textures, string text, double time, HudWidget? item,
        Color? color = null)
    {
        if (Font == null || item is { AnyArtwork: false }) return;
        var bounds = Measure(textures, text, out float scale);
        if (!bounds.HasArea()) return;
        if (item == null) DrawRun(canvas, textures, text, time, null, bounds.Position.X, scale, color ?? Colors.White);
        else foreach (var target in item.Placements)
            if (target.Enabled && target.Artwork)
                DrawRun(canvas, textures, text, time, target, bounds.Position.X, scale, target.Ink(color ?? Colors.White));
    }

    private void DrawRun(CanvasItem canvas, SkinTextures textures, string text, double time, HudWidget? item,
        float x, float scale, Color tint)
    {
        if (Metrics != null) x -= Metrics.LeftInset * scale;
        Glyph previous = default;
        foreach (char c in text)
        {
            var glyph = Lookup(textures, c);
            x -= Spacing(previous, glyph) * scale;
            float y = Anchor.Y;
            if (Metrics != null && glyph.Image != null) y -= (Metrics.Top + Metrics.Height / 2) * scale;
            var box = new Rect2(x + (glyph.Advance - glyph.Width) * scale / 2, y - glyph.Height * scale / 2,
                glyph.Width * scale, glyph.Height * scale);
            box = item?.Map(box) ?? box;
            if (glyph.Image != null)
                textures.Draw(canvas, glyph.Image, box, time, tint: tint, endX: glyph.End);
            else Punctuation(canvas, c, box, tint);
            x += glyph.Advance * scale;
            previous = glyph;
        }
    }

    private static void Punctuation(CanvasItem canvas, char c, Rect2 box, Color tint)
    {
        var center = box.GetCenter();
        float h = box.Size.Y;
        if (c == '.')
        {
            canvas.DrawCircle(center + new Vector2(0, .4f * h), .09f * h, tint, antialiased: true);
            return;
        }
        var slash = new Vector2(.31f, -.44f) * h;
        var dots = new Vector2(.21f, .26f) * h;
        canvas.DrawLine(center - slash, center + slash, tint, h * .095f, true);
        canvas.DrawCircle(center - dots, h * .135f, tint, false, h * .08f, true);
        canvas.DrawCircle(center + dots, h * .135f, tint, false, h * .08f, true);
    }
}
