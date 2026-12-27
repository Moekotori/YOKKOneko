using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// All three beats, their accents and the hold markers read the same audio-clock
// snapshot. Nothing here schedules a resume or submits input.
public partial class ResumeCountdown : Label
{
    private static readonly Color Ink = new("171324ef"), Pink = new("ff88b0"), Mint = new("7ff2dc"),
        Coral = new("ff9c9a"), Track = new("676375");
    private static readonly string[] Digits = ["", "1", "2", "3"];
    private Control beats = null!;
    private int digit;
    private float progress, pulse;
    private Color accent;
    [Export] public bool Motion { get; set; } = true;

    public override void _Ready()
    {
        beats = GetNode<Control>("Beats");
        beats.Draw += DrawBeats;
    }

    public override void _ExitTree() => beats.Draw -= DrawBeats;

    internal void Present(PlayFrame frame)
    {
        if (frame.CountdownMs <= 0 || frame.Mods.IsCinema)
        {
            if (digit == 0) return;
            digit = 0;
            Text = "";
            Hide();
            return;
        }

        double duration = frame.ResumeLeadMs > 0 ? frame.ResumeLeadMs : PlaySession.DefaultLeadMs;
        double fraction = Math.Min(1, frame.CountdownMs / duration);
        int step = (int)Math.Ceiling(fraction * 3);
        if (step != digit)
        {
            digit = step;
            Text = Digits[step];
            Show();
        }
        // Even a skipped frame goes straight to the correct part of this beat.
        progress = (float)(step - fraction * 3);
        pulse = Motion ? 1 - Mathf.SmoothStep(0, .52f, progress) : 0;
        float release = Motion ? Mathf.SmoothStep(.8f, 1, progress) : 0;
        Scale = Vector2.One * (1 + pulse * .14f - release * .09f);
        Rotation = -.05f - .045f * pulse;
        float alpha = Motion ? (float)Math.Min(1, frame.CountdownMs / Math.Min(100, duration / 6)) : 1;
        Modulate = new Color(Colors.White, alpha);
        accent = frame.RegripMask == 0 ? Coral : Mint;
        if (frame.RegripMask != 0)
            for (int i = 0; i < frame.Chart.Keys; i++)
                if ((frame.RegripMask & (1 << i)) != 0 && !frame.Lane(i).Down)
                {
                    accent = Pink;
                    break;
                }
        beats.QueueRedraw();
    }

    private void DrawBeats()
    {
        var center = beats.Size / 2;
        // The three short strokes drain with the clock, leaving the notes visible.
        for (int i = 0; i < 3; i++)
        {
            var start = center + new Vector2(-42 + i * 32, 58);
            var end = start + new Vector2(20, 0);
            float fill = Math.Clamp(digit - i - progress, 0, 1);
            Stroke(start, end, fill >= 1 ? accent : Track);
            if (fill is > 0 and < 1)
                beats.DrawLine(start - Vector2.Right * 2, start.Lerp(end, fill), accent, 5, true);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var root = center + new Vector2(side * (45 + 5 * pulse), -4);
            Stroke(root, root + new Vector2(side * (15 + 7 * pulse), -8), accent);
            Stroke(root + new Vector2(0, 12), root + new Vector2(side * (11 + 5 * pulse), 15), accent);
        }
    }

    private void Stroke(Vector2 a, Vector2 b, Color color)
    {
        beats.DrawLine(a, b, Ink, 9, true);
        beats.DrawCircle(a, 4.5f, Ink, true, -1, true);
        beats.DrawCircle(b, 4.5f, Ink, true, -1, true);
        beats.DrawLine(a, b, color, 5, true);
        beats.DrawCircle(a, 2.5f, color, true, -1, true);
        beats.DrawCircle(b, 2.5f, color, true, -1, true);
    }

    // These are drawn on the lane surface after the skin, including reversed
    // skins. A tap released between frames must never leave a check mark.
    internal static void MarkLane(CanvasItem surface, float x, float line, float width, bool reverse, bool down)
    {
        float r = Math.Clamp(width * .30f, 9, 26);
        float direction = reverse ? -1 : 1;
        var center = new Vector2(x, line - direction * (r + 22));
        surface.DrawCircle(center, r + 4, Ink, true, -1, true);
        surface.DrawCircle(center, r, down ? Mint : Pink, true, -1, true);
        var a = center + (down ? new Vector2(-.47f, -.02f) : new Vector2(-.46f, .01f * direction)) * r;
        var b = center + (down ? new Vector2(-.13f, .35f) : new Vector2(0, .47f * direction)) * r;
        var c = center + (down ? new Vector2(.49f, -.36f) : new Vector2(.46f, .01f * direction)) * r;
        if (!down) surface.DrawLine(center - new Vector2(0, .51f * direction * r), b, Ink, r * .20f, true);
        surface.DrawLine(a, b, Ink, r * .20f, true);
        surface.DrawLine(b, c, Ink, r * .20f, true);
        surface.DrawCircle(b, r * .10f, Ink, true, -1, true);
    }
}
