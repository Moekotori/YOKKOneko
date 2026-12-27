using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// Legacy score bars and Quaver gauges keep their own fill, marker and crop.
internal readonly record struct SkinMeter(Rect2 Track, float Unit)
{
    public static SkinMeter Place(SkinHud hud, SkinTextures textures, float height, float left, float width, float top = 0)
    {
        if (hud.Gauge is { } g && (g.Back ?? g.Fill) is { } basis)
        {
            float u = height / 480;
            float w = textures.LegacyWidth(basis) * g.Scale * u, h = textures.LegacyHeight(basis) * g.Scale * u;
            float x = g.Top ? 0 : g.Left ? left - w - 5 * u : left + width + 5 * u;
            float y = g.Top ? 0 : height - h - 10 * u;
            return new(new(x + g.X * u, top + y + g.Y * u, w, h), u);
        }
        if (hud.BarFill is not { } fill) return default;
        float unit = height / 768;
        return new(new(5 * unit, 16 * unit, textures.LegacyWidth(fill) * unit * 1.6f,
            textures.LegacyHeight(fill) * unit * 1.6f), unit);
    }

    private static Rect2 Background(SkinTextures textures, Sprite bg, float height)
    {
        float scale = height / 480;
        return new(0, 0, textures.LegacyWidth(bg) * scale, textures.LegacyHeight(bg) * scale);
    }

    private Vector2 MarkerSize(SkinTextures textures, Sprite marker)
    {
        float width = textures.LegacyWidth(marker) * Unit * 1.6f;
        return new(width, width * textures.Aspect(marker));
    }

    // Reserve every possible marker position once. Losing health must never
    // cause the timing rail to jump, even on skins with a large danger icon.
    public Rect2 Bounds(SkinTextures textures, SkinHud hud, float height, HudWidget item)
    {
        if (!Track.HasArea()) return item.Bounds;
        var bounds = Track;
        if (hud.ScoreBar is { } bg && textures.LegacyHeight(bg) <= 120)
            bounds = bounds.Merge(Background(textures, bg, height));
        if (hud.BarFill != null)
        {
            foreach (var marker in (ReadOnlySpan<Sprite?>)[hud.Marker, hud.Danger, hud.Critical])
            {
                if (marker == null) continue;
                var size = MarkerSize(textures, marker);
                bounds = bounds.Merge(new(new Vector2(Track.Position.X, Track.GetCenter().Y) - size / 2,
                    new Vector2(Track.Size.X + size.X, size.Y)));
            }
        }
        return item.Map(bounds);
    }

    // Large scorebar backgrounds are masks over the notes, independent of
    // health visibility, tint and positioning.
    public void DrawBackdrop(Control canvas, SkinTextures textures, SkinHud hud, double time)
    {
        if (hud.ScoreBar is not { } bg) return;
        if (!Track.HasArea() || textures.LegacyHeight(bg) > 120)
            textures.Draw(canvas, bg, Background(textures, bg, canvas.Size.Y), time);
    }

    public void Draw(SkinField canvas, SkinHud hud, float health, double time, HudWidget? item, bool showHealth)
    {
        var textures = canvas.Textures;
        bool visible = showHealth && (item == null || item.Enabled && item.Artwork);
        if (!visible || !Track.HasArea()) return;
        if (hud.ScoreBar is { } bg && textures.LegacyHeight(bg) <= 120)
        {
            var background = Background(textures, bg, canvas.Size.Y);
            textures.Draw(canvas, bg, item?.Map(background) ?? background, time, tint: item?.Tint);
        }
        var tint = item?.Tint;
        var box = item?.Map(Track) ?? Track;
        if (hud.Gauge?.Back is { } back) textures.Draw(canvas, back, box, time, tint: tint);
        float amount = Math.Clamp(health, 0, 1);
        if ((hud.Gauge?.Fill ?? hud.BarFill) is { } fill && amount > 0)
        {
            if (hud.Gauge?.Vertical == true)
                textures.Draw(canvas, fill, new(box.Position.X, box.End.Y - box.Size.Y * amount, box.Size.X,
                    box.Size.Y * amount), time, start: 1 - amount, tint: tint);
            else textures.Draw(canvas, fill, new(box.Position, box.Size * new Vector2(amount, 1)), time, endX: amount, tint: tint);
        }
        var marker = (amount < .2f ? hud.Critical : null) ?? (amount < .5f ? hud.Danger : null) ?? hud.Marker;
        if (marker == null || hud.BarFill == null) return;
        Vector2 size = MarkerSize(textures, marker) * (box.Size.X / Track.Size.X);
        Vector2 center = new(box.Position.X + box.Size.X * amount, box.GetCenter().Y);
        textures.Draw(canvas, marker, new(center - size / 2, size), time, tint: tint);
    }
}
