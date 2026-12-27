using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The white notch is the chart target. Project the input independently so
// stops, reversals and scroll groups move both ends with the actual notes.
internal static class ReplayOffsetInk
{
    private static readonly Color Early = new("69c6ff"), Late = new("ff83b3"), Exact = new("ffdc76"),
        Shadow = new("081124ed"), Miss = new("ff4b56");

    public static void Draw(Control field, PlayFrame play, int lane, float center, float width, float line,
        bool upward, double pixelsPerMs, double now, Font? pausedFont)
    {
        if (play.Offsets is not { Count: > 0 } marks) return;
        float height = field.Size.Y, sign = upward ? 1 : -1;
        double look = Math.Clamp(height / Math.Max(.05, pixelsPerMs) * 1.5, 1600, 8000);
        float radius = Math.Clamp(width * .054f, 2.5f, 6), lastLabel = float.NegativeInfinity;
        foreach (ref readonly var mark in marks.Between(lane, now - look, now + look))
        {
            float target = line + sign * play.Scroll.ProjectSpan(mark.TargetMs, mark.TargetMs, mark.ScrollGroup, hold: false).Head;
            double input = mark.TargetMs + (double)mark.ErrorMs;
            float hit = line + sign * play.Scroll.ProjectSpan(input, input, mark.ScrollGroup, hold: false).Head;
            if (Math.Min(target, hit) > height + 12 || Math.Max(target, hit) < -12) continue;
            float x = center - width * (mark.Tail ? .13f : .32f);
            Color tint = mark.ErrorMs < 0 ? Early : mark.ErrorMs > 0 ? Late : Exact;
            float top = Math.Max(-12, Math.Min(hit, target)), bottom = Math.Min(height + 12, Math.Max(hit, target));
            field.DrawRect(new(x - 2.5f, top - 1, 5, bottom - top + 2), Shadow);
            field.DrawRect(new(x - 1.5f, top, 3, Math.Max(1, bottom - top)), tint);
            if (target >= -4 && target <= height + 4)
            {
                field.DrawRect(new(x - radius - 3, target - 2, radius * 2 + 6, 4), Shadow);
                field.DrawRect(new(x - radius - 2, target - 1, radius * 2 + 4, 2), Colors.White);
            }
            if (hit < -8 || hit > height + 8) continue;
            var at = new Vector2(x, hit);
            field.DrawCircle(at, radius + 1.6f, mark.Miss ? Miss : Shadow);
            field.DrawCircle(at, radius, tint);
            if (mark.Tail) field.DrawCircle(at, radius * .53f, Shadow);
            if (pausedFont == null || width < 52 || Math.Abs(hit - lastLabel) < 22) continue;
            int size = Math.Clamp((int)(width * .22f), 12, 17);
            float left = x + radius + 4;
            float room = center + width * .5f - left - 2;
            string value = Math.Round(mark.ErrorMs, 1).ToString("+0.#;-0.#;0", System.Globalization.CultureInfo.InvariantCulture);
            float length = pausedFont.GetStringSize(value, fontSize: size).X;
            if (length > room)
            {
                size = Math.Max(11, (int)(size * room / length));
                if (pausedFont.GetStringSize(value, fontSize: size).X > room) continue;
            }
            lastLabel = hit;
            var label = new Vector2(left, hit + size * .36f);
            field.DrawStringOutline(pausedFont, label, value, HorizontalAlignment.Left, -1, size, 4, Shadow);
            field.DrawString(pausedFont, label, value, HorizontalAlignment.Left, -1, size, tint);
        }
    }
}
