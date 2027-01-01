using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Read backwards from the held mask so a long note which began outside the
// visible window (or before the bounded ring) still reaches its receptor.
public partial class KeyFlow : Control
{
    private const double Window = 1800;
    private static readonly Color[] Hues = [new("ff93ba"), new("81e9ff"), new("d2b1ff"), new("ffda84")];
    private static readonly Color Ink = new("0d1026"), Paper = new("f1f4ff");
    private PlayKeyHistory? history;
    private int keys;
    private double sampleTime;
    private int sampleMask;
    private float sampleLine;
    private Color? accent;
    private string style = "";

    internal void Configure(Color? tint, string look)
    {
        accent = tint;
        style = look;
        QueueRedraw();
    }

    internal void Present(PlayFrame frame)
    {
        keys = frame.Chart.Keys;
        history = frame.Keys;
        QueueRedraw();
    }

    internal void Sample(double seconds, int count, int mask, float line)
    {
        keys = count;
        history = null;
        sampleTime = seconds;
        sampleMask = mask;
        sampleLine = line;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (keys is < 1 or > PlayChart.MaxLanes) return;
        float step = Size.X / keys;
        float gap = Math.Min(7, step * .1f);
        int mask = history?.DownMask ?? sampleMask;
        for (int i = 0; i < keys; i++)
        {
            var rect = new Rect2(step * i + gap / 2, 0, step - gap, Size.Y);
            DrawRect(rect, new Color(Ink, style.Length == 0 ? .48f : .27f));
            if (history != null) continue;
            if (sampleLine > 0)
            {
                float span = sampleLine + 370;
                float phase = SkinDemo.DefaultPhase(sampleTime, i) - (sampleLine + 48) / span;
                DemoStroke(i, phase, (i % 3 == 1 ? 195 : 55) / span, 1, SkinDemo.DefaultSpeed, step, gap);
                DemoStroke(i, phase + .53f, 55 / span, 1, SkinDemo.DefaultSpeed, step, gap);
            }
            else
            {
                float phase = SkinDemo.Phase(sampleTime, i);
                foreach (var (from, to) in SkinDemo.Presses)
                    DemoStroke(i, phase - from, to - from, SkinDemo.Cycle, SkinDemo.Speed, step, gap);
            }
        }
        if (history != null)
        {
            Span<double> ends = stackalloc double[PlayChart.MaxLanes];
            ends.Clear();
            int active = mask;
            for (int i = 0; i < history.Count; i++)
            {
                ref readonly var edge = ref history.Recent(i);
                double age = Math.Max(0, history.NowMs - edge.TimeMs);
                if (age >= Window) break;
                if (edge.Down)
                {
                    Stroke(edge.Lane, ends[edge.Lane], age, step, gap);
                    active &= ~(1 << edge.Lane);
                }
                else
                {
                    ends[edge.Lane] = age;
                    active |= 1 << edge.Lane;
                }
            }
            for (int i = 0; i < keys; i++)
                if ((active & (1 << i)) != 0) Stroke(i, ends[i], Window, step, gap);
        }
        for (int i = 0; i < keys; i++)
        {
            bool lit = (mask & (1 << i)) != 0;
            float width = step - gap;
            float x = step * i + gap / 2;
            DrawRect(new(x, Size.Y - 4, width, 4), lit ? Paper : new Color(Hue(i), .62f));
            if (lit) DrawRect(new(x, Size.Y - 10, width, 6), new Color(Hue(i), .56f));
        }
    }

    private void DemoStroke(int lane, float since, float duration, float cycle, float speed, float step, float gap)
    {
        double length = duration * 1000 / speed;
        double age = Mathf.PosMod(since, cycle) * 1000 / speed;
        for (; age < Window + length; age += cycle * 1000 / speed)
            Stroke(lane, Math.Max(0, age - length), Math.Min(Window, age), step, gap);
    }

    private Color Hue(int lane) => accent ?? Hues[Math.Min(lane, keys - 1 - lane) % Hues.Length];

    private void Stroke(int lane, double end, double start, float step, float gap)
    {
        float bottom = Size.Y * (1 - (float)(end / Window));
        float top = Math.Max(0, Math.Min(bottom - 6, Size.Y * (1 - (float)(start / Window))));
        float x = (lane + .5f) * step;
        float width = (step - gap) * (style == "neon" ? .36f : .68f);
        var hue = Hue(lane);
        var color = new Color(hue, .24f + .74f * bottom / Size.Y);
        var body = new Rect2(x - width / 2, top, width, bottom - top);
        if (style == "neon") DrawRect(body.GrowIndividual(5, 0, 5, 0), new Color(hue, .2f));
        DrawRect(body, color);
        DrawRect(new(body.Position, new Vector2(width, Math.Min(body.Size.Y, 3))),
            new Color(hue.Lerp(Paper, .68f), color.A));
        if (style == "stripe")
            DrawRect(new(body.Position, new Vector2(3, body.Size.Y)), new Color(Paper, .8f * color.A));
    }
}
