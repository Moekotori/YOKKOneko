using System;
using Godot;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

internal sealed class AerialStage(SkinField canvas, SkinTextures textures, AerialArtwork art) : IBmsStage
{
    internal static readonly Color Pink = new("ffacd2"), Pearl = new("fff5ff"), Lilac = new("ccbbff");
    private static readonly Color Ink = new("100d24"), Bloom = new("ff66ad");
    private static readonly Color[] Grades = [new("ffcae6"), new("b7ecff"), new("ffe794"),
        new("c5aaff"), new("ff9c7b"), new("ff7191")];
    private readonly Font display = GD.Load<Font>("res://themes/fonts/display.tres");
    private float Unit => canvas.Size.Y / 1080;

    internal void Star(float x, float y, float radius, Color color) =>
        textures.Draw(canvas, art.Star, new(x - radius, y - radius, radius * 2, radius * 2), 0, tint: color);

    private void Halo(float x, float y, float w, float h, Color color) =>
        textures.Draw(canvas, art.Halo, new(x - w / 2, y - h / 2, w, h), 0, tint: color);

    private void Fade(Rect2 area, Color color, bool up = false) =>
        textures.Draw(canvas, art.Fade, area, 0, tint: color, flipY: up);

    public void Frame(float left, float width)
    {
        float u = Unit, h = canvas.Size.Y;
        canvas.DrawRect(new(left, 0, width, h), new Color(0x0b0b21d8));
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
        Fade(new(left, hit - 90 * u, width, 90 * u), new Color(Bloom, .26f), true);
        Fade(new(left, hit - 17 * u, width, 17 * u), new Color(Bloom, .72f), true);
        canvas.DrawRect(new(left, hit - 2 * u, width, 4 * u), Pearl);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side < 0 ? left : left + width;
            Halo(x, hit, 130 * u, 110 * u, Bloom);
            Star(x, hit, 30 * u, Pearl);
            Star(x + 24 * side * u, hit - 20 * u, 8 * u, Pink);
        }
    }

    public void Key(PlayFrame play, int i, float center, float width, float hit, Color accent, Font font, string caption)
    {
        ref readonly var lane = ref play.Lane(i);
        double age = play.JudgementTimeMs - Math.Max(lane.PressMs, lane.HitMs);
        float power = play.ReceptorLit(i) ? 1 : Math.Clamp(1 - (float)age / 145, 0, 1);
        float u = Math.Min(Unit, (canvas.Size.Y - hit) / 180);
        float x = center - width / 2, y = hit + 73 * u;
        if (power > 0)
        {
            float height = hit * .36f;
            textures.Draw(canvas, art.Beams[i], new(x, hit - height, width, height), 0,
                tint: new Color(1, 1, 1, .66f * power));
            Halo(center, hit, width * 2.3f, 132 * u, new Color(accent, power));
            Star(center, hit, (23 + 18 * power) * u, new Color(Pearl, power));
            Star(center - width * .3f, hit - (86 - 54 * power) * u, 11 * u, new Color(Pink, power));
        }
        if (play.Chart.Bms.IsScratch(i))
        {
            float r = Math.Min(46 * u, width * .44f);
            var pivot = new Vector2(center, y);
            canvas.DrawCircle(pivot, r, new Color(accent, .13f + .37f * power), antialiased: true);
            canvas.DrawCircle(pivot, r, accent, false, 2 * u, true);
            float angle = (float)(play.DisplayTimeMs % 5200) * Mathf.Tau / 5200 + power * .52f;
            canvas.DrawArc(pivot, r - 6 * u, angle, angle + 3.9f, 32, Pearl, 3 * u, true);
            canvas.DrawCircle(pivot + Vector2.FromAngle(angle) * (r - 6 * u), 3 * u, Pearl);
        }
        else
        {
            float w = width * .85f, h = 82 * u;
            float top = y - h / 2 + power * 3 * u;
            var box = new Rect2(center - w / 2, top, w, h);
            Fade(box, new Color(accent, .25f + .68f * power), true);
            canvas.DrawRect(box, new Color(accent, .24f + .48f * power), false, u);
            canvas.DrawLine(new(box.Position.X, box.End.Y), box.End, accent, 4 * u, true);
        }
        int size = Math.Clamp((int)Math.Min(24 * u, width * 1.1f / Math.Max(2, caption.Length)), 8, 34);
        var pos = new Vector2(x, y + size * .35f);
        canvas.DrawStringOutline(font, pos, caption, HorizontalAlignment.Center, width, size, 3, Ink);
        canvas.DrawString(font, pos, caption, HorizontalAlignment.Center, width, size, power == 1 ? Pearl : accent);
    }

    public void Gauge(float left, float width, float hit, PlayFrame play)
    {
        float u = Math.Min(Unit, (canvas.Size.Y - hit) / 180);
        float x = left + 28 * u, y = canvas.Size.Y - 32 * u, w = width - 56 * u;
        float progress = (float)Math.Clamp(play.DisplayTimeMs / Math.Max(1, play.Chart.EndMs), 0, 1);
        if (play.ShowHealth)
        {
            canvas.DrawRect(new(x, y - 16 * u, w, 4 * u), new Color(Lilac, .22f));
            canvas.DrawRect(new(x, y - 16 * u, w * (float)play.Health, 4 * u), Lilac);
        }
        canvas.DrawRect(new(x, y, w, 5 * u), new Color(Pink, .24f));
        canvas.DrawRect(new(x, y, w * progress, 5 * u), Pink);
        Halo(x + w * progress, y, 72 * u, 46 * u, new Color(Bloom, .82f));
        Star(x + w * progress, y + 2 * u, 15 * u, Pearl);
    }

    public bool HasRating(PlayFrame play) => true;

    public void Result(PlayFrame play, string combo, float center, float width, float hit)
    {
        double age = play.JudgementTimeMs - play.LastHitMs;
        float u = Math.Min(Unit, width / 362);
        float y = hit * .66f;
        float pop = Math.Clamp(1 - (float)age / 110, 0, 1);
        if (combo.Length != 0)
        {
            int digits = (int)((92 + 5 * pop) * u);
            var pos = new Vector2(center - width / 2, y);
            canvas.DrawStringOutline(display, pos, combo, HorizontalAlignment.Center, width, digits, 10, new Color(Ink, .75f));
            canvas.DrawString(display, pos, combo, HorizontalAlignment.Center, width, digits, Pearl);
        }
        if (age is < 0 or >= 440 || play.LastName.Length == 0) return;
        float alpha = Math.Clamp((440 - (float)age) / 130, 0, 1);
        var color = new Color(Grades[(int)play.LastGrade], alpha);
        float mid = y + 39 * u;
        int size = (int)(Math.Min(44, 325f / play.LastName.Length) * u);
        Halo(center, mid, 372 * u, 104 * u, new Color(Ink, .92f * alpha));
        float radius = (play.LastName.Length * size * .34f) + 24 * u;
        Star(center - radius, mid, (15 + 6 * pop) * u, color);
        Star(center + radius, mid, (15 + 6 * pop) * u, color);
        var label = new Vector2(center - width / 2, mid + size * .34f);
        canvas.DrawStringOutline(display, label, play.LastName, HorizontalAlignment.Center, width, size, 7, new Color(Ink, alpha));
        canvas.DrawString(display, label, play.LastName, HorizontalAlignment.Center, width, size, color);
    }
}
