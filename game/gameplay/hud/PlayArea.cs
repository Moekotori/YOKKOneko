using System;
using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// Lanes are still drawn in the skin's logical coordinates. The same transform
// locates their touch targets and HUD anchors. Side decorations can overhang.
internal sealed class PlayArea
{
    public Control Surface { get; }
    private readonly Control clip;
    private readonly ColorRect backdrop;
    private readonly LanePerspective perspective;

    public PlayArea(Control clip)
    {
        this.clip = clip;
        Surface = clip.GetNode<Control>("Lanes");
        backdrop = clip.GetNode<ColorRect>("LaneBackdrop");
        perspective = new(clip, Surface);
    }

    public void ResizeBuffer() => perspective.Resize();
    public void ClearPerspective() => perspective.Clear();

    public float LaneOpacity { get; private set; } = 1;

    public void ShowBackdrop(bool enabled)
    {
        if (backdrop.Visible == enabled) return;
        backdrop.Visible = enabled;
        LaneOpacity = enabled ? .22f : 1;
        Surface.QueueRedraw();
    }

    public Rect2 Bounds { get; private set; }
    private Vector2? center;
    private Vector2 stretch = Vector2.One;
    private Vector2 zoom = Vector2.One, origin;
    private float logicalLeft;
    private readonly bool touch = OS.HasFeature("mobile") || DisplayServer.IsTouchscreenAvailable();
    public bool Moved => origin != Vector2.Zero || zoom != Vector2.One;

    public void Read(Settings settings)
    {
        var area = settings.TryGetValue("PlayArea", out var value) ? value.AsGodotDictionary() : null;
        float Factor(string key) => area?.TryGetValue(key, out var factor) == true
            ? factor.AsSingle() / 100 : 1;
        center = area?.TryGetValue("center", out var position) == true ? position.AsVector2() : null;
        stretch = new Vector2(Factor("width"), Factor("height")) * Factor("scale");
    }

    public void Arrange(Vector2 size, float left, float width, float travel, bool reverse, int tilt, bool fullStage)
    {
        if (size.X <= 0 || size.Y <= 0 || width <= 0) return;
        logicalLeft = left;
        // At high magnification crop the approach edge first. Reserve room for
        // the judgement line even with an unusually short skin or a large offset.
        float limit = Math.Max(1, .9f * size.Y / Math.Max(1, size.Y - travel));
        // Leave a reachable pause corner on touchscreens even at maximum zoom.
        float available = touch ? Math.Max(size.X * .85f, size.X - 160) : size.X;
        zoom = new(Math.Min(stretch.X, available / width), Math.Min(stretch.Y, limit));
        Vector2 span = new(width * zoom.X, size.Y * Math.Min(1, zoom.Y));
        Vector2 at = center is { } point ? point * size : new(left + width / 2, size.Y / 2);
        Vector2 corner = !center.HasValue && zoom == Vector2.One
            ? new(left, 0) : (at - span / 2).Clamp(Vector2.Zero, (size - span).Max(Vector2.Zero));
        Bounds = new(corner, span);
        clip.Position = new(0, corner.Y);
        clip.Size = new(size.X, span.Y);
        // Use the visible span, even when zoom crops the scrolling surface.
        backdrop.Position = corner - clip.Position;
        backdrop.Size = span;
        origin = corner - new Vector2(left * zoom.X, reverse ? 0 : size.Y * zoom.Y - span.Y);
        Surface.Scale = zoom;
        Surface.Position = origin - clip.Position;
        float line = Surface.Position.Y + (reverse ? size.Y - travel : travel) * zoom.Y;
        perspective.Arrange(tilt, Bounds.GetCenter().X, line, reverse,
            fullStage ? float.PositiveInfinity : span.X / 2 + 96 * zoom.X);
        ((ShaderMaterial)backdrop.Material).SetShaderParameter("lane_width", perspective.Width);
    }

    public Vector2 Map(Vector2 point) => origin + point * zoom;
    // Readouts stay in the visible area when zoom crops the scrolling notes.
    public Vector2 Anchor(Vector2 point) => new(origin.X + point.X * zoom.X,
        Bounds.Position.Y + point.Y * Math.Min(zoom.Y, 1));

    public bool TryLaneX(Vector2 point, out float x)
    {
        x = 0;
        if (!Bounds.HasPoint(point)) return false;
        float relative = point.X - Bounds.Position.X;
        if (perspective.Width != Vector2.Right)
        {
            float middle = Bounds.Size.X / 2;
            relative = middle + perspective.Unproject(relative - middle, (point.Y - Bounds.Position.Y) / Bounds.Size.Y);
        }
        if (relative < 0 || relative >= Bounds.Size.X) return false;
        x = logicalLeft + relative / zoom.X;
        return true;
    }
}
