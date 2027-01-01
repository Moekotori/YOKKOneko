using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class CurvePanel : TrainingPanel
{
    private const int Bars = TrainingCurve.Width;
    private static readonly string[] Labels = ["hud.pressure", "hud.hands", "hud.density", "hud.repeats", "hud.holds"];
    private readonly Vector2[] points = new Vector2[Bars * 2], other = new Vector2[Bars * 2];
    private readonly bool[] marks = new bool[Bars];
    private CurveMode requested, metric;
    private int cursor;
    private float start, end;
    private bool fallback, marked;
    protected override int IntervalMs => 16;

    internal override void Configure(Color? color, string style, int mode)
    {
        base.Configure(color, style, mode);
        requested = (CurveMode)Math.Clamp(mode, 0, Labels.Length - 1);
    }

    protected override bool Refresh(PlayFrame? frame, int keys, bool reset)
    {
        var curve = frame?.Curve;
        double duration = curve?.EndMs ?? Math.Max(1, frame?.Chart.EndMs ?? 1);
        int next = (int)Math.Round(Math.Clamp((frame?.JudgementTimeMs ?? .54) / duration, 0, 1) * (Size.X - 26));
        if (!reset && cursor == next) return false;
        cursor = next;
        if (!reset) return true;
        metric = curve?.Effective(requested) ?? (frame == null ? requested : CurveMode.Density);
        fallback = metric == CurveMode.Hands && curve is { HasPressure: false };
        marked = false;
        start = (float)Math.Clamp((frame?.Range?.StartMs ?? 0) / duration, 0, 1);
        end = (float)Math.Clamp((frame?.Range?.EndMs ?? duration) / duration, 0, 1);
        for (int i = 0; i < Bars; i++)
        {
            float x = 13 + (i + .5f) * (Size.X - 26) / Bars;
            float a = frame == null ? Example(i, 0) : curve == null ? 0 : curve.Values(metric).Span[i] / 100f;
            float b = frame == null ? Example(i, 8) : curve == null || curve.Right.IsEmpty ? 0 : curve.Right.Span[i] / 100f;
            marks[i] = frame == null ? i is 27 or 88 or 89 : curve != null && curve.Misses.Span[i] != 0;
            marked |= marks[i];
            bool pair = metric == CurveMode.Hands;
            points[2 * i] = new(x, pair ? 58 : 84);
            points[2 * i + 1] = new(x, points[2 * i].Y - a * (pair ? 24 : 50));
            other[2 * i] = new(x, 60);
            other[2 * i + 1] = new(x, 60 + b * 24);
        }
        return true;
    }

    private float Example(int bin, int phase)
    {
        float t = bin + phase + (int)metric * 23;
        return .1f + .85f * MathF.Abs(MathF.Sin(t * .12f) * (.71f + .29f * MathF.Cos(t * 1.3f)));
    }

    public override void _Draw()
    {
        Legend(fallback ? "hud.hands_nps" : Labels[(int)metric], 12, 22, 235, Paper);
        if (marked) Legend("hud.previous_miss", 238, 22, Size.X - 251, Rose, HorizontalAlignment.Right);
        float width = Size.X - 26;
        bool pair = metric == CurveMode.Hands;
        DrawMultiline(points, pair ? Accent : Soft, width / Bars * .69f);
        if (pair) DrawMultiline(other, Rose, width / Bars * .69f);
        if (start > 0) DrawRect(new Rect2(13, 31, width * start, 55), new Color("10111eaa"));
        if (end < 1) DrawRect(new Rect2(13 + width * end, 31, width * (1 - end), 55), new Color("10111eaa"));
        DrawRect(new Rect2(13, 89, width, 3), Rail);
        DrawRect(new Rect2(13, 89, cursor, 3), Accent);
        for (int i = 0; i < Bars; i++)
            if (marks[i]) DrawRect(new Rect2(13 + i * width / Bars, 89, width / Bars + .2f, 4), Rose);
        float x = 13 + cursor;
        DrawLine(new(x, 30), new(x, 92), Paper, 2);
        DrawCircle(new(x, 90), 4, Paper);
    }
}
