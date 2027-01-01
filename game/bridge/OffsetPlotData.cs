using System;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

// Attached to a stopped round. Keep the buffers in managed memory until
// the report is actually opened. Dragging the selection never repacks them.
public partial class OffsetPlotData : RefCounted
{
    internal OffsetSeries Series { get; init; } = null!;
    public int FirstMs => Series.StartMs;
    public int LastMs => Series.EndMs;
    public int Lanes => Series.Keys;
    public float PeakMs => Series.PeakMs;
    public bool HasTails => Series.HasTails;

    public Dictionary Measure(int from, int to, int lane, int kind)
    {
        var stats = Series.Statistics(from, to, lane, (OffsetKind)kind);
        return new()
        {
            ["count"] = stats.Count, ["early"] = stats.Early, ["late"] = stats.Late,
            ["mean"] = stats.MeanMs, ["spread"] = stats.SpreadMs, ["ur"] = stats.UnstableRate
        };
    }

    // One lookup on tap, never on hover or every frame of a drag.
    public Dictionary Inspect(int lane, int kind, Rect2 area, float scaleMs, Vector2 tap)
    {
        var edge = (OffsetKind)kind;
        float best = 16 * 16;
        OffsetPoint? found = null;
        var scale = Scale(area, scaleMs);
        foreach (ref readonly var point in Series.Points)
        {
            if (!point.Matches(lane, edge)) continue;
            var pos = Position(point, area, scale);
            float distance = pos.DistanceSquaredTo(tap);
            if (distance > best) continue;
            (best, found) = (distance, point);
        }
        if (found is not { } hit) return new();
        return new()
        {
            ["time"] = hit.TargetMs, ["error"] = hit.ErrorMs, ["lane"] = hit.Lane, ["tail"] = hit.Tail
        };
    }

    private Vector2 Scale(Rect2 area, float limit) =>
        new(area.Size.X / Math.Max(1, LastMs - FirstMs), area.Size.Y / (2 * Math.Max(1, limit)));

    private Vector2 Position(in OffsetPoint point, Rect2 area, Vector2 scale) =>
        new(area.Position.X + scale.X * (point.TargetMs - FirstMs), area.GetCenter().Y - point.ErrorMs * scale.Y);

    public Array<Vector2[]> Marks(int lane, int kind, Rect2 area, float scaleMs)
    {
        // Batches of short vertical strokes, grouped by sign for draw_multiline.
        static int Group(in OffsetPoint point) => point.Miss ? 3 : point.ErrorMs < 0 ? 0 : point.ErrorMs > 0 ? 1 : 2;
        var edge = (OffsetKind)kind;
        Span<int> sizes = stackalloc int[4];
        sizes.Clear();
        foreach (ref readonly var point in Series.Points)
            if (point.Matches(lane, edge)) sizes[Group(point)] += 2;
        var batches = new Vector2[4][];
        for (int i = 0; i < batches.Length; i++) batches[i] = new Vector2[sizes[i]];
        sizes.Clear();
        var scale = Scale(area, scaleMs);
        foreach (ref readonly var point in Series.Points)
        {
            if (!point.Matches(lane, edge)) continue;
            var mark = Position(point, area, scale);
            int group = Group(point);
            batches[group][sizes[group]++] = new(mark.X, mark.Y - 1.6f);
            batches[group][sizes[group]++] = new(mark.X, mark.Y + 1.6f);
        }
        return new(batches);
    }
}
