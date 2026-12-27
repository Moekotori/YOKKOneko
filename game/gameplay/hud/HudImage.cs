using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// The editor has a draggable empty slot for a missing image. Only real
// textures enter play. Preserve aspect ratio even for very tall artwork.
public partial class HudImage : TextureRect
{
    private static readonly Color Ink = new("11152bc8"), Paper = new("eeeafa"), Accent = new("ff94bc");
    private bool preview;
    internal bool HasContent => preview || Texture != null;

    internal void Bind(Settings? settings, bool sample)
    {
        preview = sample;
        var asset = settings?.TryGetValue("texture", out var value) == true ? value.As<Texture2D>() : null;
        var original = asset?.GetSize() ?? new Vector2(320, 200);
        var size = original * (320 / Mathf.Max(original.X, original.Y));
        // Duplicating a TextureRect copies its texture, but we restore the
        // design rect before measuring each placement.
        if (Texture == asset && Size.IsEqualApprox(size)) return;
        Texture = asset;
        Size = size;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!preview || Texture != null) return;
        var center = Size * .5f;
        DrawRect(new(Vector2.Zero, Size), Ink);
        DrawRect(new(Vector2.Zero, Size), new Color(Accent, .9f), false, 2);
        var icon = center - new Vector2(0, 21);
        DrawRect(new Rect2(icon - new Vector2(32, 25), new Vector2(64, 50)), Accent, false, 3);
        DrawCircle(icon + new Vector2(15, -10), 5, Accent, antialiased: true);
        DrawPolyline([icon + new Vector2(-32, 13), icon + new Vector2(-11, -7),
            icon + new Vector2(3, 7), icon + new Vector2(12, 1), icon + new Vector2(32, 18)], Accent, 3, true);
        DrawString(GetThemeDefaultFont(), new(0, center.Y + 54), Tr("hud.choose_image"),
            HorizontalAlignment.Center, Size.X, 22, Paper);
    }
}
