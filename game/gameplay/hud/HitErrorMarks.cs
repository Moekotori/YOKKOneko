using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Gameplay.HitErrorBar;

namespace YokkoNeko.Gameplay;

// The static rail survives redraws of the trail. Only incoming events need
// projection. The bounded history also reconstructs the same image on seek.
public partial class HitErrorMarks : Node2D
{
    private const double LifetimeMs = 2400, ResponseMs = 72;
    [Export] private Texture2D Tick { get; set; } = null!;
    private static readonly Color Shadow = new("090e19");
    private readonly Vector2[] chevron = new Vector2[3];
    private readonly record struct Mark(double At, double Offset, Grade Grade, bool Release);
    private HitErrorBar bar = null!;
    private readonly Mark[] history = new Mark[HitTimings.Capacity];
    private HitErrorTicks ticks = null!;
    private int first, count;
    private double now;
    private float center, half, vertical, railY;
    internal bool Active => count != 0;

    public override void _EnterTree() => ticks = new();
    public override void _ExitTree() => ticks.Dispose();

    internal void Fit(HitErrorBar owner, float scale, float inset, float y)
    {
        bar = owner;
        float width = bar.Size.X;
        center = width / 2;
        ticks.Fit(width);
        half = center - inset;
        vertical = scale;
        railY = y;
        QueueRedraw();
    }

    internal void Reset() => first = count = 0;

    internal void Append(in HitErrorScale axis, ReadOnlySpan<HitTiming> hits)
    {
        foreach (ref readonly var hit in hits)
        {
            int index = (first + count) % history.Length;
            history[index] = new(hit.TimeMs, axis.Position(hit), hit.Grade, hit.Edge != TimingEdge.Press);
            if (count == history.Length) first = (first + 1) % history.Length;
            else count++;
        }
    }

    internal void Advance(double time)
    {
        now = time;
        while (count > 0 && now - history[first].At >= LifetimeMs)
        {
            first = (first + 1) % history.Length;
            count--;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (half <= 0 || !bar.HasScale) return;
        double weighted = 0, weights = 0;
        for (int i = 0; i < count; i++)
        {
            ref readonly var mark = ref history[(first + i) % history.Length];
            double age = Math.Max(0, now - mark.At);
            float fade = (float)(1 - age / LifetimeMs);
            float x = (float)(center + mark.Offset * half);
            // Grow across the axis, with the longer end pointing up on press and down on release.
            float enter = 1 - Math.Min(1, (float)(age / 90));
            float shrink = (1 - fade) * (1 - fade);
            float extent = vertical * (1 - .3f * enter * enter * enter) * (1 - .65f * shrink * shrink);
            float direction = mark.Release ? 1 : -1;
            float y = railY - direction * 5 * extent, end = railY + direction * 12 * extent;
            bool newest = i == count - 1;
            var ink = bar.GradeInk(mark.Grade);
            if (newest) ink = ink.Lerp(Colors.White, .65f);
            float opacity = (newest ? 1 : .77f) * (1 - shrink);
            ticks.Set(i, x, y, end, newest ? 2.2f : 1.8f, new(ink, opacity));
            if (mark.Release) continue;

            // Only the average eases in. Individual ticks never travel from
            // the previous hit. Use event age, independent of render cadence.
            double t = Math.Min(1, age / ResponseMs);
            double weight = fade * fade * t * t * (3 - 2 * t);
            weighted += mark.Offset * weight;
            weights += weight;
        }
        ticks.Draw(this, count, Tick);
        // Keep zero visible even when a chord stacks several ticks on it.
        Vector2 zero = new(center, railY);
        float radius = Math.Max(2.5f, 4.5f * vertical);
        DrawCircle(zero, radius, bar.GradeInk(Grade.Perfect), antialiased: true);
        DrawCircle(zero, radius * .52f, Shadow, antialiased: true);
        if (weights <= 0) return;
        float mean = (float)(center + weighted / weights * half);
        float alpha = (float)Math.Min(1, weights * 4);
        float span = Math.Max(3, 5 * vertical);
        chevron[0] = new(mean - span, railY - 19 * vertical);
        chevron[1] = new(mean, railY - 15 * vertical);
        chevron[2] = new(mean + span, chevron[0].Y);
        DrawPolyline(chevron, new Color(Shadow, .65f * alpha), 4 * vertical, true);
        DrawPolyline(chevron, new Color(Colors.White, alpha), Math.Max(1.3f, 2.5f * vertical), true);
    }
}
