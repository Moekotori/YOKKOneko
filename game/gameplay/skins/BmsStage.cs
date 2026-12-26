using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// GenericTheme's stage wraps the usual SkinField projection. All images are
// borrowed from this field's texture table and released with the skin.
internal sealed class BmsStage(SkinField canvas, SkinTextures textures, GenericArtwork art) : IBmsStage
{
    private readonly Texture2D judge = textures.Single(art.Judge)!;
    private readonly Texture2D gauge = textures.Single(art.Gauge)!;
    private static readonly Color Silver = new("e6ebf5");
    private static readonly Color Rail = new("222326"), Panel = new("08090d");
    private float Unit => canvas.Size.Y / 1080;

    public void Frame(float left, float width)
    {
        float edge = 5 * Unit;
        canvas.DrawRect(new(left, 0, width, canvas.Size.Y), Rail);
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

    public void Key(PlayFrame play, int i, float center, float width, float hit, Color accent, Font font, string caption)
    {
        ref readonly var lane = ref play.Lane(i);
        bool pressed = play.ReceptorLit(i);
        double age = play.JudgementTimeMs - Math.Max(lane.PressMs, lane.HitMs);
        float strength = pressed ? 1 : Math.Clamp(1 - (float)age / 110, 0, 1);
        float x = center - width / 2;
        if (strength > 0)
        {
            float height = hit * .52f;
            textures.Draw(canvas, art.Beams[i], new(x, hit - height, width, height), 0,
                tint: new Color(1, 1, 1, strength * .88f));
        }
        float unit = Math.Min(Unit, (canvas.Size.Y - hit) / 158);
        float top = hit + 16 * unit, h = 88 * unit;
        canvas.DrawRect(new(x, top, width, h), new Color(accent, .16f + .69f * strength));
        canvas.DrawRect(new(x, top + h, width, 4 * unit), accent);
        if (play.Chart.Bms.IsScratch(i)) ScratchTrack.Draw(canvas, x, hit, width, age, pressed, unit);
        int size = Math.Clamp((int)Math.Min(23 * unit, width * 1.15f / Math.Max(2, caption.Length)), 9, 32);
        canvas.DrawStringOutline(font, new(x, top + h / 2 + size * .35f), caption,
            HorizontalAlignment.Center, width, size, 3, Panel);
        canvas.DrawString(font, new(x, top + h / 2 + size * .35f), caption,
            HorizontalAlignment.Center, width, size, Colors.White);
    }

    public void Gauge(float left, float width, float hit, PlayFrame play)
    {
        // Use track progress when the selected rules have no health gauge.
        double amount = play.ShowHealth ? play.Health : play.DisplayTimeMs / Math.Max(1, play.Chart.EndMs);
        int active = (int)Math.Round(amount * 50);
        float step = width / 50;
        float h = Math.Min(35 * Unit, (canvas.Size.Y - hit) * .19f);
        for (int i = 0; i < 50; i++)
        {
            canvas.DrawTextureRectRegion(gauge, new(left + i * step, canvas.Size.Y - h * 1.7f, step * .85f, h),
                new(i < active ? 0 : 16, 35, 8, 35));
        }
    }

    public bool HasRating(PlayFrame play) => play.Rules.Family == JudgeFamily.Bms &&
        play.LastName == play.Rules.GradeName(play.LastGrade);

    public void Result(PlayFrame play, string combo, float center, float width, float hit)
    {
        double age = play.JudgementTimeMs - play.LastHitMs;
        bool native = HasRating(play);
        int row = native && play.LastGrade == Grade.Perfect ? (int)(Math.Max(0, age) / 80 % 3) : 3;
        float scale = Math.Min(Unit * .86f, width * .9f / Math.Max(227, combo.Length * 54));
        float y = hit * .75f;
        if (native && age is >= 0 and < 440)
        {
            var source = play.LastGrade switch
            {
                Grade.Perfect or Grade.Great => new Rect2(0, row * 84, 227, 84),
                Grade.Good => new Rect2(0, 420, 227, 84),
                Grade.Ok => new Rect2(227, 420, 227, 84),
                _ => new Rect2(454, 420, 227, 84)
            };
            canvas.DrawTextureRectRegion(judge, new(center - 113.5f * scale, y - 42 * scale,
                227 * scale, 84 * scale), source);
        }
        float x = center - combo.Length * 27 * scale;
        foreach (char c in combo)
        {
            canvas.DrawTextureRectRegion(judge, new(x, y - 130 * scale, 55 * scale, 84 * scale),
                new(227 + (c - '0') * 55, row * 84, 55, 84));
            x += 54 * scale;
        }
    }
}
