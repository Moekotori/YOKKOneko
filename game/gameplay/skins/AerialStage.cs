using System;
using Godot;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

internal sealed class AerialStage(Control canvas, SkinTextures textures, AerialArtwork art) : IBmsStage
{
    internal static readonly Color Pink = new("ffacd2"), Pearl = new("fff5ff"), Lilac = new("ccbbff");
    private static readonly Color Ink = new("100d24"), Bloom = new("ff66ad");
    private float Unit => canvas.Size.Y / 1080;

    internal void Star(float x, float y, float radius, Color color, CanvasItem? target = null) =>
        textures.Draw(target ?? canvas, art.Star, new(x - radius, y - radius, radius * 2, radius * 2), 0, tint: color);

    internal void Halo(float x, float y, float w, float h, Color color, CanvasItem? target = null) =>
        textures.Draw(target ?? canvas, art.Halo, new(x - w / 2, y - h / 2, w, h), 0, tint: color);

    private void Fade(Rect2 area, Color color, bool up = false) =>
        textures.Draw(canvas, art.Fade, area, 0, tint: color, flipY: up);

    public void Frame(float left, float width, bool translucent)
    {
        float u = Unit, h = canvas.Size.Y;
        if (!translucent) canvas.DrawRect(new(left, 0, width, h), new Color(0x0b0b21d8));
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side < 0 ? left : left + width;
            Halo(x, h * .8f, 94 * u, h, new Color(Pink, .24f));
            canvas.DrawRect(new(x - 1.5f * u, 0, 3 * u, h), new Color(Pearl, .68f));
            canvas.DrawLine(new(x + side * 8 * u, 0), new(x + side * 8 * u, h), new Color(Lilac, .52f), u);
        }
    }

    public void Line(float left, float width, float hit)
    {
        float u = Unit;
        canvas.DrawRect(new(left, hit, width, canvas.Size.Y - hit), Ink);
        Fade(new(left, hit, width, canvas.Size.Y - hit), new Color(0x5f3169b0));
        Fade(new(left, hit - 64 * u, width, 64 * u), new Color(Bloom, .21f), true);
        Fade(new(left, hit - 12 * u, width, 12 * u), new Color(Bloom, .65f), true);
        canvas.DrawRect(new(left, hit - 1.5f * u, width, 3 * u), Pearl);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side < 0 ? left : left + width;
            Halo(x, hit, 88 * u, 76 * u, Bloom);
            Star(x, hit, 20 * u, Pearl);
            Star(x + 18 * side * u, hit - 14 * u, 5 * u, Pink);
        }
    }

    // The lower half of the deck belongs to the timing rail and the two meters.
    private const float KeyCenter = 55, DiscRadius = 36, DiscRim = 2;
    internal const float DeckHeight = 190;
    private float KeyUnit(float hit) => Math.Min(Unit, (canvas.Size.Y - hit) / DeckHeight);
    // Include the pressed key's rim and the outer scratch ring.
    public float KeyBottom(float hit) => hit + (KeyCenter + DiscRadius + DiscRim / 2) * KeyUnit(hit);

    public void Key(StageKey key, int i, float center, float width, float hit, Color accent, Font font, string caption)
    {
        float power = key.Light(145), flash = key.Flash(power);
        float u = KeyUnit(hit);
        float x = center - width / 2, y = hit + KeyCenter * u;
        if (power > 0)
        {
            float height = hit * .28f;
            textures.Draw(canvas, art.Beams[i], new(x, hit - height, width, height), 0,
                tint: new Color(1, 1, 1, .48f * power));
        }
        if (flash > 0)
        {
            Halo(center, hit, width * 1.65f, 78 * u, new Color(accent, .84f * flash));
            Star(center, hit, (11 + 10 * flash) * u, new Color(Pearl, flash));
            Star(center - width * .3f, hit - (56 - 33 * flash) * u, 6 * u, new Color(Pink, flash));
        }
        if (key.Scratch)
        {
            float r = Math.Min(DiscRadius * u, width * .44f);
            var pivot = new Vector2(center, y);
            canvas.DrawCircle(pivot, r, new Color(accent, .13f + .37f * power), antialiased: true);
            canvas.DrawCircle(pivot, r, accent, false, DiscRim * u, true);
            float angle = (float)(key.TimeMs % 5200) * Mathf.Tau / 5200 + power * .52f;
            canvas.DrawArc(pivot, r - 6 * u, angle, angle + 3.9f, 32, Pearl, 3 * u, true);
            canvas.DrawCircle(pivot + Vector2.FromAngle(angle) * (r - 6 * u), 3 * u, Pearl);
        }
        else
        {
            float w = width * .85f, h = 62 * u;
            float top = y - h / 2 + key.Depth(power) * 3 * u;
            var box = new Rect2(center - w / 2, top, w, h);
            Fade(box, new Color(accent, .25f + .68f * power), true);
            canvas.DrawRect(box, new Color(accent, .24f + .48f * power), false, u);
            canvas.DrawLine(new(box.Position.X, box.End.Y), box.End, accent, 4 * u, true);
        }
        int size = Math.Clamp((int)Math.Min(24 * u, width * 1.1f / Math.Max(2, caption.Length)), 8, 34);
        key.PrepareCaption(canvas, y);
        var pos = new Vector2(x, y + size * .35f);
        canvas.DrawStringOutline(font, pos, caption, HorizontalAlignment.Center, width, size, 3, Ink);
        canvas.DrawString(font, pos, caption, HorizontalAlignment.Center, width, size, key.Down ? Pearl : accent);
    }
}
