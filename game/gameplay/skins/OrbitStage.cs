using System;
using Godot;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// The same cabinet is drawn by the round, the skin picker and the HUD editor.
internal sealed class OrbitStage(Control canvas, SkinTextures textures, OrbitArtwork art) : IBmsStage
{
    internal static readonly Color Black = new("03070e"), Steel = new("42546e"), Ice = new("e7f7ff"),
        Cyan = new("61dcff"), Red = new("ff3458"), Amber = new("ffc052");
    private static readonly Color Deck = new("0d1624");
    internal string LayoutName { get; } = art.Layout.Label;
    internal BmsMonitor? Screen => art.Screen;
    internal bool Double => art.Layout.Double;
    private float Unit => canvas.Size.Y / 1080;
    private float HeightUnit(float hit) => Math.Min(Unit, (canvas.Size.Y - hit) / 179);
    public float KeyBottom(float hit) => hit + 133 * HeightUnit(hit);

    public void Frame(float left, float width, bool translucent)
    {
        float u = Unit, h = canvas.Size.Y;
        if (translucent)
        {
            canvas.DrawRect(new(left - 13 * u, 0, 13 * u, h), Black);
            canvas.DrawRect(new(left + width, 0, 13 * u, h), Black);
        }
        else canvas.DrawRect(new(left - 13 * u, 0, width + 26 * u, h), Black);
        if (Double) canvas.DrawRect(new(left + width / 2 - 6 * u, 0, 12 * u, h), Deck);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side < 0 ? left : left + width;
            canvas.DrawRect(new(x + (side < 0 ? -11 : 3) * u, 0, 8 * u, h), Steel);
            canvas.DrawRect(new(x + (side < 0 ? -8 : 6) * u, 0, 2 * u, h), new Color(0x8198b3ff));
            canvas.DrawLine(new(x + side * u, 0), new(x + side * u, h), new Color(Cyan, .45f), u);
        }
    }

    public void Line(float left, float width, float hit)
    {
        float u = HeightUnit(hit);
        canvas.DrawRect(new(left, hit, width, canvas.Size.Y - hit), Deck);
        canvas.DrawRect(new(left, hit + 12 * u, width, 121 * u), Black);
        canvas.DrawRect(new(left, hit - 9 * u, width, 18 * u), new Color(Red, .21f));
        canvas.DrawRect(new(left, hit - 3 * u, width, 7 * u), Red);
        canvas.DrawRect(new(left, hit - u, width, 2 * u), new Color(0xffecdbff));
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side < 0 ? left : left + width;
            canvas.DrawRect(new(x + (side < 0 ? -17 : 0) * u, hit - 6 * u, 17 * u, 12 * u), Red);
            textures.Draw(canvas, art.Flare, new(x - 42 * u, hit - 32 * u, 84 * u, 64 * u), 0, tint: Red);
        }
    }

    public void Key(StageKey key, int i, float center, float width, float hit, Color accent, Font font, string caption)
    {
        float u = HeightUnit(hit), x = center - width * .5f;
        float power = key.Light(156), flash = key.Flash(power);
        if (power > 0)
        {
            float beam = hit * (.21f + .21f * power);
            textures.Draw(canvas, art.Beams[i], new(x, hit - beam, width, beam), 0, tint: new Color(1, 1, 1, power));
        }
        if (flash > 0)
        {
            textures.Draw(canvas, art.Flare, new(center - width * 1.4f, hit - 70 * u, width * 2.8f, 140 * u),
                0, tint: new Color(accent, flash));
            textures.Draw(canvas, art.Flare, new(x - width / 2, hit - 38 * u, width * 2, 76 * u),
                0, tint: new Color(Ice, flash));
        }
        float cy = hit + 69 * u;
        if (key.Scratch)
        {
            float r = Math.Min(50 * u, width * .43f);
            var pivot = new Vector2(center, cy);
            canvas.DrawCircle(pivot, r + 2 * u, Red, false, (2 + power * 3) * u, true);
            float angle = (float)(key.TimeMs % 3600) * .1f + 48 * power;
            textures.DrawImage(canvas, art.Disc, new(center - r, cy - r, r * 2, r * 2),
                0, 0, 0, 1, null, null, 1, false, false, false, i == 0 ? angle : -angle);
        }
        else
        {
            bool raised = accent.R < .6f;
            float h = (raised ? 74 : 88) * u;
            cy += (raised ? -12 : 7) * u + 4 * u * key.Depth(power);
            var box = new Rect2(x + width * .055f, cy - h / 2, width * .89f, h);
            textures.Draw(canvas, art.Keycaps[i], box, 0);
            if (power > 0) canvas.DrawRect(box.Grow(-2 * u), new Color(accent, .67f * power));
            canvas.DrawRect(new(center - width * .25f, cy + h * .23f, width * .5f, 3 * u),
                power > 0 ? Ice : raised ? Cyan : Steel);
        }
        if (caption.Length == 0 || u < .28f) return;
        int size = Math.Max(7, (int)Math.Min(22 * u, width * 1.24f / Math.Max(2, caption.Length)));
        key.PrepareCaption(canvas, cy);
        var pos = new Vector2(x, cy + size * .28f);
        if (key.Scratch) canvas.DrawStringOutline(font, pos, caption, HorizontalAlignment.Center, width, size, 4, Black);
        canvas.DrawString(font, pos, caption, HorizontalAlignment.Center, width, size,
            key.Scratch || accent.R < .6f ? Ice : Black);
    }
}
