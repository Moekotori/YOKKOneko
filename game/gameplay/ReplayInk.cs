using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Slim ribbon at the right edge of each lane. White cap = down, pink tick = up.
// Keep the short history below the receptors so early releases stay readable.
internal static class ReplayInk
{
    private static readonly Color Fill = new("62f6e6bc"), Shadow = new("070e1ce6"), Release = new("ff659e");

    public static void Draw(Control field, PlayFrame play, int lane, float center, float width,
        float line, bool upward, double pixelsPerMs, double now)
    {
        if (play.Presses is not { } keys) return;
        float height = field.Size.Y, w = Math.Clamp(width * .127f, 3, 19);
        float left = center + width * .31f;
        double look = Math.Clamp(height / Math.Max(.05, pixelsPerMs) * 1.5, 1600, 8000);
        foreach (ref readonly var key in keys.Between(lane, now - look, now + look))
        {
            var p = play.Scroll.ProjectSpan(key.Down, key.Up, key.Group);
            float y1 = line + (upward ? p.Min : -p.Max), y2 = line + (upward ? p.Max : -p.Min);
            if (y1 > height + 6 || y2 < -6) continue;
            float top = Math.Max(-6, y1), length = Math.Max(2, Math.Min(height + 6, y2) - top);
            field.DrawRect(new(left - 1.5f, top - 2, w + 3, length + 4), Shadow);
            field.DrawRect(new(left, top, w, length), Fill);
            float down = line + (upward ? p.Head : -p.Head), up = line + (upward ? p.Tail : -p.Tail);
            if (down >= -5 && down <= height + 5)
                field.DrawRect(new(left - 2, down - 2, w + 4, 4), Colors.White);
            if (key.Released && up >= -5 && up <= height + 5)
                field.DrawRect(new(left - 3, up - 2, w + 6, 4), Release);
        }
    }
}
