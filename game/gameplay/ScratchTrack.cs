using System;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

internal static class ScratchTrack
{
    public static readonly Color Accent = new("ff547c");
    private static readonly Color Vinyl = new("16162e");
    private static readonly Color Ring = new("ff97ae");

    public static int Stripe(BmsLayout layout, int lane, int count)
    {
        if (!layout.Manual && !layout.Double) return Math.Min(lane, count - 1 - lane);
        int key = (lane - layout.FirstKey) % layout.Width;
        return Math.Min(key, layout.Width - 1 - key);
    }

    public static void Draw(CanvasItem canvas, float x, float line, float width, double age, bool down, float scale = 1)
    {
        var centre = new Vector2(x + width / 2, line + 57 * scale);
        float radius = Math.Min(40 * scale, width * .41f);
        float turn = (float)Math.Clamp(age / 240, 0, 1);
        float angle = -1.2f + 2.8f * turn * (2 - turn);
        canvas.DrawCircle(centre, radius, Vinyl, true, -1, true);
        canvas.DrawCircle(centre, radius, down ? Colors.White : Accent, false, 3, true);
        canvas.DrawCircle(centre, radius * .78f, new Color(Ring, .38f), false, 1, true);
        canvas.DrawArc(centre, radius * .87f, angle, angle + .55f, 12, Ring, 3, true);
        canvas.DrawCircle(centre, radius * .58f, new Color(Accent, down ? .94f : .42f), true, -1, true);
    }
}
