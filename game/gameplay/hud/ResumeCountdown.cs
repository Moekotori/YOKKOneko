using System;
using System.Globalization;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Digits, progress and hold markers share the audio-clock snapshot.
public partial class ResumeCountdown : Label
{
    private static readonly Color Ink = new("171324ef"), Pink = new("ff88b0"), Mint = new("7ff2dc"),
        Coral = new("ff9c9a"), Track = new("676375");
    private Control beats = null!;
    private double shownSeconds;
    private float remaining, pulse, halfWidth;
    private Color accent;
    [Export] public bool Motion { get; set; } = true;

    public override void _Ready()
    {
        beats = GetNode<Control>("Beats");
        beats.Draw += DrawBeats;
    }

    public override void _ExitTree() => beats.Draw -= DrawBeats;

    internal void Arrange(Rect2 lanes, bool upscroll)
    {
        float inset = Math.Min(lanes.Size.Y / 2, Math.Max(76, lanes.Size.Y * .48f));
        float y = upscroll ? lanes.End.Y - inset : lanes.Position.Y + inset;
        Position = new Vector2(lanes.GetCenter().X, y) - Size / 2;
    }

    internal void Present(PlayFrame frame)
    {
        double duration = frame.CountdownDurationMs;
        double ms = Math.Min(frame.CountdownMs, duration);
        if (ms <= 0 || frame.Mods.IsCinema)
        {
            if (shownSeconds == 0) return;
            shownSeconds = 0;
            Text = "";
            Hide();
            return;
        }

        // A half-second setting starts with a short first beat (2.5 → 2 → 1).
        double seconds = Math.Ceiling(ms / 1000);
        double step = Math.Min(seconds, Math.Ceiling(duration / 500) / 2);
        if (step != shownSeconds)
        {
            shownSeconds = step;
            Text = step.ToString("0.#", CultureInfo.InvariantCulture);
            halfWidth = GetThemeFont("font").GetStringSize(Text, fontSize: GetThemeFontSize("font_size")).X / 2;
            Show();
        }
        remaining = (float)(ms / duration);
        float progress = (float)((step - ms / 1000) / (step == seconds ? 1 : .5));
        pulse = Motion ? 1 - Mathf.SmoothStep(0, .52f, progress) : 0;
        Scale = Vector2.One * (1 + pulse * .08f);
        float alpha = Motion ? (float)Math.Min(1, ms / Math.Min(100, duration / 6)) : 1;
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
        var start = center + new Vector2(-48, 45);
        var end = start + new Vector2(96, 0);
        Stroke(start, end, Track);
        Stroke(start, start.Lerp(end, remaining), accent);
        for (int side = -1; side <= 1; side += 2)
        {
            var root = center + new Vector2(side * (halfWidth + 14 + 4 * pulse), -4);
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
