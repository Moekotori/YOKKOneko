using System;
using Godot;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// GenericTheme's stage wraps the usual SkinField projection. All images are
// borrowed from this field's texture table and released with the skin.
internal sealed class BmsStage(Control canvas, SkinTextures textures, GenericArtwork art) : IBmsStage
{
    internal Texture2D Judge { get; } = textures.Single(art.Judge)!;
    internal Texture2D Gauge { get; } = textures.Single(art.Gauge)!;
    private static readonly Color Silver = new("e6ebf5");
    private static readonly Color Rail = new("222326"), Panel = new("08090d");
    private float Unit => canvas.Size.Y / 1080;

    public void Frame(float left, float width, bool translucent)
    {
        float edge = 5 * Unit;
        if (!translucent) canvas.DrawRect(new(left, 0, width, canvas.Size.Y), Rail);
        textures.Draw(canvas, art.Frame, new(left - edge, 0, edge, canvas.Size.Y), 0);
        textures.Draw(canvas, art.Frame, new(left + width, 0, edge, canvas.Size.Y), 0);
    }

    public void Line(float left, float width, float hit)
    {
        float unit = Unit;
        canvas.DrawRect(new(left, hit, width, canvas.Size.Y - hit), Panel);
        textures.Draw(canvas, art.Glow, new(left, hit - 52 * unit, width, 48 * unit), 0,
            tint: new Color(1, 1, 1, .42f));
        textures.Draw(canvas, art.Line, new(left, hit - 10 * unit, width, 10 * unit), 0);
        canvas.DrawRect(new(left, hit, width, 2 * unit), Silver);
    }

    private const float KeyInset = 16, KeyHeight = 88, KeyRim = 4;
    private float KeyUnit(float hit) => Math.Min(Unit, (canvas.Size.Y - hit) / 158);
    public float KeyBottom(float hit) => hit + (KeyInset + KeyHeight + KeyRim) * KeyUnit(hit);

    public void Key(StageKey key, int i, float center, float width, float hit, Color accent, Font font, string caption)
    {
        bool pressed = key.Down;
        double age = key.AgeMs;
        float strength = key.Light(110);
        float x = center - width / 2;
        if (strength > 0)
        {
            float height = hit * .52f;
            textures.Draw(canvas, art.Beams[i], new(x, hit - height, width, height), 0,
                tint: new Color(1, 1, 1, strength * .88f));
        }
        float unit = KeyUnit(hit);
        float top = hit + KeyInset * unit, h = KeyHeight * unit;
        canvas.DrawRect(new(x, top, width, h), new Color(accent, .16f + .69f * strength));
        canvas.DrawRect(new(x, top + h, width, KeyRim * unit), accent);
        if (key.Scratch) ScratchTrack.Draw(canvas, x, hit, width, age, pressed, unit);
        int size = Math.Clamp((int)Math.Min(23 * unit, width * 1.15f / Math.Max(2, caption.Length)), 9, 32);
        key.PrepareCaption(canvas, top + h / 2);
        canvas.DrawStringOutline(font, new(x, top + h / 2 + size * .35f), caption,
            HorizontalAlignment.Center, width, size, 3, Panel);
        canvas.DrawString(font, new(x, top + h / 2 + size * .35f), caption,
            HorizontalAlignment.Center, width, size, Colors.White);
    }
}
