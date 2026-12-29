using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// A single deck leaves a framed area for artwork.
internal sealed class GenericHud(PlayField target, BmsStage stage) : BmsHud(target)
{
    private static readonly Color Panel = new("0c0d11"), Rim = new("484a52");
    private static readonly Color Shade = new("070911af");

    private float unit;
    public override Rect2 DisplayBounds => Background.HasArea() ? Background.Grow(6) : default;

    public override void Arrange(float left, float right, float hit)
    {
        var size = field.Size;
        float room = size.X - right;
        bool side = left < 110 && room > 670;
        float x = side ? right + 38 : Math.Min(36, left * .08f);
        float available = side ? room - 76 : left - x * 2;
        float header = side ? Math.Clamp(available / 1130, .55f, 1) : Math.Min(1, available / 420);
        header = Math.Max(.3f, header);
        float top = side ? 14 : 50;
        float score = header * (side ? .78f : 1);
        PlaceScore(size.X - 38, top, score);
        Place("Timing", size.X - 38, size.Y - 240, Math.Clamp((room - 86) / 480, .35f, .8f), true);
        float height = Math.Min(size.Y - 348, available * 9 / 16);
        float width = height * 16 / 9;
        Background = side ? new(right + (room - width) / 2, 146 + (size.Y - 348 - height) / 2, width, height) : default;
        var bounds = field.PlayBounds;
        float h = Math.Min(35 * Unit, (bounds.End.Y - hit) * .19f);
        Widgets.Health.UseArtwork(new(left, bounds.End.Y - h * 1.7f, right - left, h));
        if (Background.HasArea()) Widgets.Progress.UseArtwork(new(Math.Max(0, left / 2 - 6), 34, 12, field.Size.Y - 68));
        unit = Math.Min(Unit * .86f, (right - left) * .9f / 227);
        float mid = (right + left) * .5f, y = Mathf.Lerp(bounds.Position.Y, hit, .75f);
        Widgets.Rating.UseArtwork(new(mid - 113.5f * unit, y - 42 * unit, 227 * unit, 84 * unit));
        Widgets.Combo.UseArtwork(new(mid - 81 * unit, y - 130 * unit, 162 * unit, 84 * unit));
        if (Widgets.Rating.Artwork)
            field.Rating.Position = new(mid - field.Rating.Size.X / 2, y - field.Rating.Size.Y / 2);
    }

    public override void DrawBackdrop(CanvasItem canvas, float left, float right)
    {
        var size = field.Size;
        if (!Background.HasArea())
        {
            canvas.DrawRect(new(Vector2.Zero, size), Shade);
            return;
        }
        var b = Background;
        canvas.DrawRect(new(0, 0, left, size.Y), Panel);
        canvas.DrawRect(new(right, 0, size.X - right, b.Position.Y), Panel);
        canvas.DrawRect(new(right, b.End.Y, size.X - right, size.Y - b.End.Y), Panel);
        canvas.DrawRect(new(right, b.Position.Y, b.Position.X - right, b.Size.Y), Panel);
        canvas.DrawRect(new(b.End.X, b.Position.Y, size.X - b.End.X, b.Size.Y), Panel);
        canvas.DrawRect(b.Grow(3), Rim, false, 5);
    }

    public override void Gauges(float health, float progress, bool showHealth)
    {
        foreach (var time in Widgets.Progress.Placements)
        if (time.Enabled && time.Artwork)
        {
            var rail = time.Source;
            time.Begin(field);
            field.DrawRect(rail, time.Ink(Rim));
            field.DrawRect(rail.Grow(-2), new Color(Colors.Black, time.Tint.A));
            field.DrawRect(new(rail.Position.X + 2, rail.Position.Y + 2 + progress * (rail.Size.Y - 12),
                8, 8), time.Ink(Colors.White));
            time.End(field);
        }
        // With health disabled the untouched skin mirrors time on its bottom meter.
        foreach (var meter in Widgets.Health.Placements)
        {
            if (!meter.Artwork || (showHealth ? !meter.Enabled : meter != Widgets.Health || !Widgets.Progress.Original)) continue;
            var box = showHealth ? meter.Bounds : meter.Source;
            int active = (int)Math.Round((showHealth ? health : progress) * 50);
            float step = box.Size.X / 50;
            for (int i = 0; i < 50; i++)
                field.DrawTextureRectRegion(stage.Gauge,
                    new(box.Position.X + i * step, box.Position.Y, step * .85f, box.Size.Y),
                    new(i < active ? 0 : 16, 35, 8, 35), showHealth ? meter.Tint : Colors.White);
        }
    }

    public override bool HasRating(PlayFrame play) => Widgets.Rating.AnyArtwork && play.Rules.Family == JudgeFamily.Bms &&
        play.LastName == play.Rules.GradeName(play.LastGrade);

    public override void Result(string combo, string name, Grade grade, BmsMotion motion, bool native)
    {
        bool rainbow = native && grade == Grade.Perfect;
        int row = rainbow ? (int)motion.Palette % 3 : 3;
        float blend = rainbow ? Mathf.SmoothStep(0, 1, motion.Palette - (int)motion.Palette) : 0;
        if (native && motion.Opacity > 0)
        {
            var source = grade switch
            {
                Grade.Perfect or Grade.Great => new Rect2(0, row * 84, 227, 84),
                Grade.Good => new Rect2(0, 420, 227, 84),
                Grade.Ok => new Rect2(227, 420, 227, 84),
                _ => new Rect2(454, 420, 227, 84)
            };
            foreach (var rating in Widgets.Rating.Placements)
            {
                if (!rating.Enabled || !rating.Artwork) continue;
                rating.BeginPulse(field, motion.RatingScale, motion.Lift);
                Glyph(rating.Source, source, rating.Ink(new Color(Colors.White, motion.Opacity)), row, blend);
                rating.End(field, pulse: true);
            }
        }
        foreach (var item in Widgets.Combo.Placements)
        {
            if (!item.Enabled || !item.Artwork || combo.Length == 0) continue;
            item.BeginPulse(field, motion.ComboScale);
            float x = item.Source.GetCenter().X - combo.Length * 27 * unit;
            foreach (char c in combo)
            {
                var digit = new Rect2(x, item.Source.Position.Y, 55 * unit, 84 * unit);
                Glyph(digit, new(227 + (c - '0') * 55, row * 84, 55, 84), item.Tint, row, blend);
                x += 54 * unit;
            }
            item.End(field, pulse: true);
        }
    }

    private void Glyph(Rect2 target, Rect2 source, Color tint, int row, float blend)
    {
        // Compensate for source-over so the crossfade does not dim the digits.
        float next = tint.A * blend;
        if (next < 1)
            field.DrawTextureRectRegion(stage.Judge, target, source, new Color(tint, (tint.A - next) / (1 - next)));
        if (next > 0)
        {
            source.Position = new(source.Position.X, (row + 1) % 3 * 84);
            field.DrawTextureRectRegion(stage.Judge, target, source, new Color(tint, next));
        }
    }
}
