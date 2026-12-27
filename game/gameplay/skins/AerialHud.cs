using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Gameplay.AerialStage;

namespace YokkoNeko.Gameplay;

// The field stays clear outside the lanes except for the score and optional BGA.
internal sealed class AerialHud : BmsHud
{
    private readonly AerialStage stage;
    private readonly Font font;
    private readonly Color accuracyColor;
    private float edge, header;
    private static readonly Color Ink = new("100d24"), Bloom = new("ff66ad");
    private static readonly Color[] Grades = [new("ffcae6"), new("b7ecff"), new("ffe794"),
        new("c5aaff"), new("ff9c7b"), new("ff7191")];
    private float u;
    private const float StarRadius = 15;
    public override Rect2 DisplayBounds => BgaFrame.HasArea() ? BgaFrame.Grow(18 * Unit) : default;

    // The moving star needs its full swept area, even before the song starts.
    public override Rect2 ProgressBounds(HudWidget time) => time.Bounds.Grow(time.Bounds.Size.Y * StarRadius / 5);

    public AerialHud(PlayField field, AerialStage stage) : base(field)
    {
        this.stage = stage;
        font = field.Score.GetThemeFont("font");
        accuracyColor = field.Accuracy.GetThemeColor("font_color");
    }

    public override void Restore()
    {
        foreach (var item in Widgets.HitError.Placements) ((HitErrorBar)item.Node).SetPalette(null);
        field.Accuracy.AddThemeColorOverride("font_color", accuracyColor);
        base.Restore();
    }

    public override void Arrange(float left, float right, float hit)
    {
        foreach (var item in Widgets.HitError.Placements) ((HitErrorBar)item.Node).SetPalette(Grades);
        field.Accuracy.AddThemeColorOverride("font_color", Pink);
        var size = field.Size;
        // Prefer the right panel, but don't squeeze a BGA against a moved deck.
        bool onLeft = size.X - right < 200 * Unit && left >= 200 * Unit;
        float side = onLeft ? left : size.X - right;
        float margin = Math.Min(42 * Unit, side * .1f);
        float room = Math.Max(0, side - 2 * margin);
        header = Math.Clamp(room / 420, .32f, .68f);
        edge = (onLeft ? left : size.X) - margin;
        PlaceScore(edge, 35 + 13 * header, header);
        Place("Timing", edge, size.Y - 175, Math.Clamp(room / 480, .32f, .9f), true);
        u = Math.Min(Unit * .82f, (right - left) / 362);
        var bounds = field.PlayBounds;
        float gaugeUnit = Math.Min(Math.Min(Unit, (right - left) / 120), (bounds.End.Y - hit) / DeckHeight);
        float x = left + 28 * gaugeUnit, y = bounds.End.Y - 24 * gaugeUnit, w = right - left - 56 * gaugeUnit;
        Widgets.Health.UseArtwork(new(x, y - 18 * gaugeUnit, w, 4 * gaugeUnit));
        Widgets.Progress.UseArtwork(new(x, y, w, 5 * gaugeUnit));
        float mid = (right + left) / 2, baseline = Mathf.Lerp(bounds.Position.Y, hit, .59f);
        Widgets.Combo.UseArtwork(new(mid - 128 * u, baseline - 85 * u, 256 * u, 96 * u));
        Widgets.Rating.UseArtwork(new(mid - 150 * u, baseline + 12 * u, 300 * u, 54 * u));
        float width = Math.Min(room, size.Y * .74f), height = Math.Min(width, size.Y * .61f);
        BgaFrame = width < 160 * Unit ? default : new((onLeft ? 0 : right) + (side - width) / 2,
            (size.Y - height) / 2, width, height);
    }

    public override void DrawBgaTrim(Control picture)
    {
        float scale = Math.Min(Unit, picture.Size.X / 350);
        var frame = new Rect2(Vector2.Zero, picture.Size).Grow(6 * scale);
        picture.DrawRect(frame, new Color(Pearl, .68f), false, scale);
        foreach (var corner in (ReadOnlySpan<Vector2>)[frame.Position, frame.End])
        {
            stage.Halo(corner.X, corner.Y, 48 * scale, 36 * scale, new Color(Bloom, .80f), picture);
            stage.Star(corner.X, corner.Y, 12 * scale, Pearl, picture);
        }
    }

    private void ScoreHeader()
    {
        foreach (var score in Widgets.Score.Placements)
        {
            if (!score.Enabled || score.Style.Length != 0 || header <= .32f) continue;
            score.Begin(field);
            float y = 35;
            float end = edge;
            int fs = Math.Max(11, (int)(21 * header));
            var pink = score.Ink(Pink);
            stage.Star(end - 10 * header, y, 14 * header, pink, field);
            field.DrawString(font, new(end - 164 * header, y + fs * .35f),
                "S C O R E", HorizontalAlignment.Right, 130 * header, fs, pink);
            var rule = new Color(pink, pink.A * .43f);
            field.DrawLine(new(end - 243 * header, y), new(end - 154 * header, y), rule, 1.5f);
            score.End(field);
        }
    }

    public override void Gauges(float health, float progress, bool showHealth)
    {
        foreach (var hp in Widgets.Health.Placements)
        if (hp.Enabled && hp.Artwork && showHealth)
        {
            var bar = hp.Bounds;
            field.DrawRect(bar, hp.Ink(new Color(Lilac, .22f)));
            field.DrawRect(new(bar.Position, new Vector2(bar.Size.X * health, bar.Size.Y)), hp.Ink(Lilac));
        }
        foreach (var time in Widgets.Progress.Placements)
        {
            if (!time.Enabled || !time.Artwork) continue;
            var box = time.Bounds;
            float unit = box.Size.Y / 5, end = box.Position.X + box.Size.X * progress;
            field.DrawRect(box, time.Ink(new Color(Pink, .24f)));
            field.DrawRect(new(box.Position, new Vector2(box.Size.X * progress, box.Size.Y)), time.Ink(Pink));
            stage.Halo(end, box.Position.Y, 72 * unit, 46 * unit, time.Ink(new Color(Bloom, .82f)), field);
            stage.Star(end, box.Position.Y + 2 * unit, StarRadius * unit, time.Ink(Pearl), field);
        }
    }

    public override bool HasRating(PlayFrame play) => Widgets.Rating.AnyArtwork;

    public override void Result(string combo, string name, Grade grade, double age, bool native)
    {
        ScoreHeader();
        foreach (var item in Widgets.Combo.Placements)
        if (combo.Length != 0 && item.Enabled && item.Artwork)
        {
            float pop = Math.Clamp(1 - (float)age / 110, 0, 1);
            int digits = (int)((92 + 5 * pop) * u);
            float w = Math.Max(item.Source.Size.X, combo.Length * digits);
            var pos = new Vector2(item.Source.GetCenter().X - w / 2, item.Source.Position.Y + 85 * u);
            item.Begin(field);
            field.DrawStringOutline(font, pos, combo, HorizontalAlignment.Center, w, digits, 10, new Color(Ink, .75f * item.Tint.A));
            field.DrawString(font, pos, combo, HorizontalAlignment.Center, w, digits, item.Ink(Pearl));
            item.End(field);
        }
        foreach (var rating in Widgets.Rating.Placements)
        {
            if (!rating.Enabled || !rating.Artwork || age is < 0 or >= 440 || name.Length == 0) continue;
            float alpha = rating.Tint.A * Math.Clamp((440 - (float)age) / 130, 0, 1);
            var color = new Color(Grades[(int)grade], alpha);
            var mid = rating.Source.GetCenter();
            int size = (int)(Math.Min(44, 325f / name.Length) * u);
            rating.Begin(field);
            stage.Halo(mid.X, mid.Y, 372 * u, 104 * u, new Color(Ink, .92f * alpha), field);
            float radius = (name.Length * size * .34f) + 24 * u;
            stage.Star(mid.X - radius, mid.Y, (15 + 6 * (1 - alpha)) * u, color, field);
            stage.Star(mid.X + radius, mid.Y, (15 + 6 * (1 - alpha)) * u, color, field);
            var label = new Vector2(mid.X - 181 * u, mid.Y + size * .34f);
            field.DrawStringOutline(font, label, name, HorizontalAlignment.Center, 362 * u, size, 7, new Color(Ink, alpha));
            field.DrawString(font, label, name, HorizontalAlignment.Center, 362 * u, size, color);
            rating.End(field);
        }
    }
}
