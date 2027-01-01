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
    private static readonly Color Shadow = new("060c1dd9");
    private readonly record struct Mark(double At, double Offset, Grade Grade, bool Release);
    private HitErrorBar bar = null!;
    private readonly Mark[] history = new Mark[HitTimings.Capacity];
    private HitErrorTicks ticks = null!;
    private int first, count;
    private double now;
    private float center, half, band;
    internal bool Active => count != 0;

    public override void _EnterTree() => ticks = new();
    public override void _ExitTree() => ticks.Dispose();

    internal void Fit(HitErrorBar owner, float vertical, float railBand)
    {
        bar = owner;
        float width = bar.Size.X;
        center = width / 2;
        ticks.Fit(width);
        half = center - Inset;
        band = railBand;
        Scale = new(1, vertical);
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
        if (half <= 0) return;
        double weighted = 0, weights = 0;
        for (int i = 0; i < count; i++)
        {
            ref readonly var mark = ref history[(first + i) % history.Length];
            double age = Math.Max(0, now - mark.At);
            float fade = (float)(1 - age / LifetimeMs);
            float x = (float)(center + mark.Offset * half);
            float sign = mark.Release ? 1 : -1;
            bool newest = i == count - 1;
            float y = RailY + sign * band, end = RailY + sign * (newest ? 14 : 12);
            ticks.Set(i, x, y - sign, end + sign, newest ? 2.5f : 2, new(Shadow, .8f * fade));
            ticks.Set(i + count, x, y, end, newest ? 1.5f : 1, new(newest ? Colors.White : bar.GradeInk(mark.Grade), fade));
            if (mark.Release) continue;

            // Only the average eases in. Individual ticks never travel from
            // the previous hit. Use event age, independent of render cadence.
            double t = Math.Min(1, age / ResponseMs);
            double weight = fade * fade * t * t * (3 - 2 * t);
            weighted += mark.Offset * weight;
            weights += weight;
        }
        ticks.Draw(this, count);
        if (weights <= 0) return;
        float mean = (float)(center + weighted / weights * half);
        float alpha = (float)Math.Min(1, weights * 4);
        var shadow = new Color(Shadow, alpha * Shadow.A);
        var ink = new Color(Colors.White, alpha);
        Vector2 left = new(mean - 5, 1), tip = new(mean, 5), right = new(mean + 5, 1);
        DrawLine(left, tip, shadow, 4, true);
        DrawLine(tip, right, shadow, 4, true);
        DrawLine(left, tip, ink, 2, true);
        DrawLine(tip, right, ink, 2, true);
    }
}
