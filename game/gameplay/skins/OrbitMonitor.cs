using System;
using Godot;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Gameplay.OrbitStage;

namespace YokkoNeko.Gameplay;

// Static console trim is redrawn on layout changes. The video itself stays in
// StoryboardCanvas, including when the player switches skins in the pause menu.
internal sealed class OrbitMonitor(PlayField target, OrbitStage stage, Font display)
{
    private static readonly Color Panel = new("0a111e"), Quiet = new("8aa4c2");
    private readonly Font body = target.Accuracy.GetThemeFont("font");
    private Rect2 aperture;
    private int tempo = -1, seconds = -1;
    private string bpm = "", remaining = "";
    public float Scale { get; private set; }
    public Vector2 Header { get; private set; }
    public Rect2 Timeline { get; private set; }
    // The lower strip stays visible even when the progress widget is moved.
    // Include both text rows and the recessed display's registration marks.
    public Rect2 DisplayBounds => aperture.HasArea()
        ? aperture.GrowIndividual(12 * Scale, aperture.Position.Y - Header.Y + 48 * Scale,
            12 * Scale, 12 * Scale) : default;
    public Rect2 ReadoutBounds => aperture.HasArea()
        ? new(aperture.Position.X, Timeline.Position.Y - 40 * Scale, aperture.Size.X, 88 * Scale) : default;

    public Rect2 Layout(float left, float right)
    {
        var size = target.Size;
        float u = size.Y / 1080;
        bool reverse = left > size.X - right + 1;
        float room = reverse ? left : size.X - right;
        float margin = Math.Min(room * .09f, 59 * u);
        float w = Math.Min(1270 * u, room - 2 * margin);
        if (w < 330 * u) return aperture = default;
        float h = Math.Min(714 * u, w * .75f);
        float x = (reverse ? 0 : right) + (room - w) / 2;
        float y = (size.Y - h) / 2;
        if (stage.Screen is { Width: > 0, Height: > 0 } screen)
        {
            // Retain the supplied destination inside the free space. A moved
            // or widened deck has priority over a legacy fixed resolution.
            float scale = Math.Min(1, Math.Min(w / (size.X * screen.Width), h / (size.Y * screen.Height)));
            float requested = size.X * screen.Width * scale;
            if (requested >= 330 * u && size.Y * screen.Height * scale >= 170 * u)
            {
                w = requested;
                h = size.Y * screen.Height * scale;
                float start = reverse ? 0 : right;
                x = Math.Clamp(screen.X * size.X, start + margin, Math.Max(start + margin, start + room - margin - w));
                y = Math.Clamp(screen.Y * size.Y, 183 * u, Math.Max(183 * u, size.Y - 183 * u - h));
            }
        }
        Scale = Math.Min(u, w / 960);
        aperture = new(x, y, w, h);
        Header = new(x + w, y - 97 * Scale);
        Timeline = new(x + 190 * Scale, y + h + 101 * Scale, w - 380 * Scale, 7 * Scale);
        return aperture;
    }

    public void Draw(CanvasItem canvas)
    {
        Rect2 r = aperture;
        var size = target.Size;
        if (!r.HasArea())
        {
            canvas.DrawRect(new(Vector2.Zero, size), new Color(Panel, .52f));
            return;
        }
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X, s = Scale;
        canvas.DrawRect(new(0, 0, size.X, y), Panel);
        canvas.DrawRect(new(0, r.End.Y, size.X, size.Y - r.End.Y), Panel);
        canvas.DrawRect(new(0, y, x, r.Size.Y), Panel);
        canvas.DrawRect(new(r.End.X, y, size.X - r.End.X, r.Size.Y), Panel);
        // A recessed surround with four illuminated registration marks.
        canvas.DrawRect(r.Grow(10 * s), Steel, false, 2 * s);
        canvas.DrawRect(r.Grow(5 * s), Black, false, 9 * s);
        for (int a = -1; a <= 1; a += 2)
        for (int b = -1; b <= 1; b += 2)
        {
            Vector2 corner = r.GetCenter() + new Vector2(a, b) * (r.Size / 2 + Vector2.One * 10 * s);
            canvas.DrawLine(corner, corner - new Vector2(a * 42 * s, 0), Ice, 3 * s);
            canvas.DrawLine(corner, corner - new Vector2(0, b * 14 * s), Ice, 3 * s);
        }
        float top = Header.Y;
        var origin = new Vector2(x + 38 * s, top);
        canvas.DrawCircle(origin, 29 * s, Ice, false, 5 * s, true);
        canvas.DrawArc(origin, 36 * s, -2.6f, .9f, 48, Cyan, 4 * s, true);
        canvas.DrawCircle(origin + Vector2.FromAngle(.9f) * 36 * s, 5 * s, Red, antialiased: true);
        canvas.DrawLine(origin - new Vector2(42, -13) * s, origin + new Vector2(42, -13) * s, Cyan, 4 * s, true);
        Label(canvas, "ORBIT", x + 96 * s, top + 6 * s, 245, 47, Ice);
        Label(canvas, stage.LayoutName, x + 98 * s, top + 35 * s, 245, 19, Quiet, body: true);
        if (target.Widgets.Score is { Enabled: true, Original: true })
            Label(canvas, "SCORE", Header.X - 224 * s, top - 30 * s, 185, 17, Quiet, true, true);
        if (target.Widgets.Accuracy is { Enabled: true, Original: true })
            Label(canvas, "ACCURACY", Header.X, top - 30 * s, 185, 17, Quiet, true, true);
        canvas.DrawLine(new(Header.X - 213 * s, top - 33 * s), new(Header.X - 213 * s, top + 35 * s), Steel, 2 * s);
        float baseline = Timeline.Position.Y;
        Label(canvas, "BPM", x, baseline - 21 * s, 176, 17, Quiet, body: true);
        Label(canvas, "TIME LEFT", r.End.X, baseline - 21 * s, 176, 17, Quiet, true, true);
        if (!target.Widgets.Progress.Original) return;
        for (int i = 0; i <= 40; ++i)
        {
            float tick = Timeline.Position.X + Timeline.Size.X * i / 40;
            canvas.DrawLine(new(tick, baseline - 7 * s), new(tick, baseline - (i % 10 == 0 ? 22 : 12) * s), Steel, 2 * s);
        }
    }

    public void Readouts(PlayFrame? play)
    {
        if (!aperture.HasArea()) return;
        var values = new HudValues(default, play, 0, 0, 0);
        int nextBpm = values.Read(HudValue.BPM), nextTime = values.Read(HudValue.Remaining);
        if (tempo != nextBpm) bpm = values.Format(HudValue.BPM, tempo = nextBpm);
        if (seconds != nextTime) remaining = values.Format(HudValue.Remaining, seconds = nextTime);
        float y = Timeline.Position.Y + 33 * Scale;
        Label(target, bpm, aperture.Position.X, y, 180, 44, Amber);
        Label(target, remaining, aperture.End.X, y, 180, 44, Ice, true);
    }

    private void Label(CanvasItem canvas, string text, float x, float y, float width, int size, Color ink,
        bool right = false, bool body = false)
    {
        float w = width * Scale;
        canvas.DrawString(body ? this.body : display, new(right ? x - w : x, y), text,
            right ? HorizontalAlignment.Right : HorizontalAlignment.Left, w, Math.Max(7, (int)(size * Scale)), ink);
    }
}
