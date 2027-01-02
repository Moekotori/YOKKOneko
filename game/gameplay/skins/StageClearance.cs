using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// Only the active key set is measured. A paused preview can use these same
// fractions without reading a texture back from the GPU.
internal sealed class StageClearance
{
    private readonly SpriteRows[] keys;
    private readonly SpriteRows hint, top, bottom;
    private readonly StageBorder? left, right, overlay;

    // Called by the same worker that decodes the selected skin. Never access
    // a scene node, a texture or a rendering API on this path.
    public static StageClearance? Measure(PreparedSkin? skin, SkinLayout layout, CancellationToken token) =>
        skin == null ? null : new(skin, layout, token);

    private StageClearance(PreparedSkin skin, SkinLayout layout, CancellationToken token)
    {
        Dictionary<int, SpriteRows> cache = new();
        keys = new SpriteRows[skin.Mode.Keys * 2];
        for (int i = 0; i < keys.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            keys[i] = SpriteRows.Measure(layout.KeyImage(skin.Mode, i / 2, i % 2 != 0), skin.Images, cache,
                skin.Mode.Lanes[i / 2].Color);
        }
        // A cover can reuse a key texture. Its solid end is part of the art.
        cache.Clear();
        hint = SpriteRows.Measure(skin.Mode.Hint, skin.Images, cache, hint: true);
        if (layout.Variant != SkinLayout.HideStageCover)
        {
            top = SpriteRows.Measure(skin.Mode.Top, skin.Images, cache);
            bottom = SpriteRows.Measure(skin.Mode.Bottom, skin.Images, cache);
        }
        if (layout.Plain) return;
        token.ThrowIfCancellationRequested();
        if (skin.Mode.Left is { } l) left = new(l, true, skin.Images);
        if (skin.Mode.Right is { } r) right = new(r, false, skin.Images);
        if (skin.Mania != null && skin.Mode.Hud?.ScoreBar is { } bg)
            overlay = new(bg, false, skin.Images);
    }

    // Return the far edge in lane coordinates. Both idle and pressed artwork
    // count, even during a rest, so a new chord cannot move the HUD.
    public float KeyEdge(SkinField field)
    {
        if (field.Deck != null) return field.LaneY(field.Deck.KeyBottom(field.Travel));
        var mode = field.Mode;
        bool reverse = field.Upscroll;
        float edge = field.ReceptorLine(0);
        void Include(Rect2 rect)
        {
            if (!rect.HasArea()) return;
            edge = reverse ? Math.Min(edge, rect.Position.Y) : Math.Max(edge, rect.End.Y);
        }
        for (int i = 0; i < mode.Keys; i++)
        {
            float line = field.ReceptorLine(i);
            float reach = mode.Centered ? field.NoteHeight(i, mode.Lanes[i].Tap) / 2 : 0;
            edge = reverse ? Math.Min(edge, line - reach) : Math.Max(edge, line + reach);
            Include(keys[2 * i].Crop(field.KeyBounds(i, field.KeyImage(i, false)), field.FlipManiaStage));
            Include(keys[2 * i + 1].Crop(field.KeyBounds(i, field.KeyImage(i, true)), field.FlipManiaStage));
        }
        if (mode.Hint is { } image) Include(hint.Crop(field.HintBounds(image), field.FlipManiaStage));
        return edge;
    }

    public Rect2 Top(SkinField field) => field.TopCover is { } image
        ? top.Crop(field.TopBounds(image), field.FlipManiaStage) : default;

    public Rect2 Bottom(SkinField field) => field.BottomCover is { } image
        ? bottom.Crop(field.BottomBounds(image), field.FlipManiaStage) : default;

    public StageBorder.Projection Side(SkinField field, PlayArea area, bool onRight)
    {
        var side = onRight ? right : left;
        if (side == null) return default;
        var scale = area.Surface.Scale;
        float width = field.SideWidth(onRight ? field.Mode.Right! : field.Mode.Left!) * scale.X;
        return new(side, area.Map(Vector2.Zero).Y, field.Size.Y * scale.Y, width);
    }

    public StageBorder.Projection Overlay(SkinField field, PlayArea area)
    {
        if (overlay == null || field.Mode.Hud?.ScoreBar is not { } bg) return default;
        var textures = field.Textures;
        float unit = field.Size.Y / 480;
        if (textures.LegacyHeight(bg) <= 120) return default;
        return new(overlay, area.Map(Vector2.Zero).Y, textures.LegacyHeight(bg) * unit * area.Surface.Scale.Y,
            textures.LegacyWidth(bg) * unit * area.Surface.Scale.X);
    }
}
