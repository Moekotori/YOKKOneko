using System;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Pages;

// Paint the same monochrome marks as the time-pair view. Keep the visible spans
// and signed distances on this side of the bridge, including folded holds.
public partial class PreviewNotePainter : RefCounted
{
    private StyleBox note = null!;
    private Color body, release, highlight;
    private double lightMs;
    public float HitFraction => ManiaScroll.DefaultHitFraction;

    public void SetStyle(StyleBox head, Color hold, Color tail, Color light, double durationMs) =>
        (note, body, release, highlight, lightMs) = (head, hold, tail, light, durationMs);

    public void Paint(Control canvas, PreviewProjection projection, double now, double windowMs,
        float gap, float thickness)
    {
        var scroll = projection.Scroll;
        var size = canvas.Size;
        float line = size.Y * HitFraction;
        float pitch = size.X / scroll.Keys, width = pitch - gap;
        float inset = width * .115f;
        scroll.BeginFrame(now, line / windowMs, line - size.Y - thickness, line + thickness);
        float last = float.NegativeInfinity;
        foreach (float distance in scroll.VisibleBars())
        {
            float y = line - distance;
            if (y < 0 || y >= size.Y || Math.Abs(distance) < thickness || Math.Abs(y - last) < thickness) continue;
            canvas.DrawRect(new Rect2(0, y, size.X, 1.5f), new Color(0xffffff29u));
            last = y;
        }
        for (int lane = 0; lane < scroll.Keys; lane++)
        {
            float x = lane * pitch + gap / 2;
            var visible = scroll.VisibleNotes(lane, out double elapsed);
            foreach (int index in visible)
            {
                var path = scroll.Project(lane, index, out bool hold);
                if (hold)
                {
                    float top = Math.Max(0, line - path.Max), bottom = Math.Min(size.Y, line - path.Min);
                    if (bottom > top)
                        canvas.DrawRect(new Rect2(x + inset, top, width - 2 * inset, bottom - top), body);
                    float tail = line - path.Tail;
                    if (tail >= 0 && tail < size.Y)
                        canvas.DrawRect(new Rect2(x + inset, tail, width - 2 * inset, Math.Min(3, size.Y - tail)), release);
                }
                float head = line - path.Head;
                float start = Math.Max(0, head - thickness), end = Math.Min(head, size.Y);
                if (end > start)
                    canvas.DrawStyleBox(note, new Rect2(x, start, width, end - start));
            }
            if (elapsed < lightMs)
                Light(canvas, x, line, width, (float)Math.Min(1, 1 - elapsed / lightMs));
        }
    }

    public void Light(Control canvas, float x, float line, float width, float strength)
    {
        canvas.DrawRect(new Rect2(x, line - 18, width, 23), new Color(highlight, strength * .12f));
        canvas.DrawRect(new Rect2(x, line - 4, width, 9), new Color(highlight, strength * .28f));
        canvas.DrawRect(new Rect2(x, line - 1, width, 4), new Color(highlight, strength));
    }
}
