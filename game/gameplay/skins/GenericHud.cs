using System;
using Godot;

namespace YokkoNeko.Gameplay;

// A single deck leaves a framed area for artwork. A centred field puts
// the song and score controls on opposite sides of the lanes.
internal sealed class GenericHud(PlayField target) : BmsHud(target)
{
    private static readonly Color Panel = new("0c0d11"), Rim = new("484a52");
    private static readonly Color Shade = new("070911af");

    public override void Arrange(float left, float right, float hit)
    {
        var size = field.Size;
        float room = size.X - right;
        bool side = left < 110 && room > 670;
        float x = side ? right + 38 : Math.Min(36, left * .08f);
        float available = side ? room - 76 : left - x * 2;
        float scale = Math.Clamp(available / Math.Max(Widget("Speed").Size.X, 565), .3f, 1);
        float header = side ? Math.Clamp(available / 1130, .55f, 1) : Math.Min(1, available / 420);
        header = Math.Max(.3f, header);
        float top = side ? 14 : 50;
        Place("Heading", x, top, header);
        Place("Version", x, top + 67 * header, header);
        Place("Modifiers", side ? x + 457 * header : x, side ? 25 : top + 134 * header, header * .9f);
        float score = header * (side ? .78f : 1);
        Place("Score", size.X - 38, side ? 5 : top, score, true);
        Place("Accuracy", size.X - 38, (side ? 5 : top) + 101 * score, score, true);
        Place("Speed", x, size.Y - 176 * scale, scale);
        Place("Retry", x, size.Y - 79 * scale, scale);
        Place("Pause", size.X - 38, size.Y - 133, Math.Min(1, room / 300), true);
        Place("Timing", size.X - 38, size.Y - 240, Math.Clamp((room - 86) / 480, .35f, .8f), true);
        float height = Math.Min(size.Y - 348, available * 9 / 16);
        float width = height * 16 / 9;
        Background = side ? new(right + (room - width) / 2, 146 + (size.Y - 348 - height) / 2, width, height) : default;
        field.Rating.Position = new((left + right - field.Rating.Size.X) / 2, hit * .75f - field.Rating.Size.Y / 2);
    }

    public override void Draw(float left, float right, double progress)
    {
        var size = field.Size;
        if (!Background.HasArea())
        {
            field.DrawRect(new(Vector2.Zero, size), Shade);
            return;
        }
        var b = Background;
        field.DrawRect(new(0, 0, left, size.Y), Panel);
        field.DrawRect(new(right, 0, size.X - right, b.Position.Y), Panel);
        field.DrawRect(new(right, b.End.Y, size.X - right, size.Y - b.End.Y), Panel);
        field.DrawRect(new(right, b.Position.Y, b.Position.X - right, b.Size.Y), Panel);
        field.DrawRect(new(b.End.X, b.Position.Y, size.X - b.End.X, b.Size.Y), Panel);
        field.DrawRect(b.Grow(3), Rim, false, 5);
        float track = size.Y - 80;
        field.DrawRect(new(left / 2 - 6, 34, 12, track + 12), Rim);
        field.DrawRect(new(left / 2 - 4, 36, 8, track + 8), Colors.Black);
        field.DrawRect(new(left / 2 - 4, 36 + (float)progress * track, 8, 8), Colors.White);
    }
}
