using System;
using System.Collections.Generic;
using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// One placement applies to a native Control and to any artwork the skin paints
// for it. The transform is cached when the layout changes, never per glyph.
internal sealed class HudWidget(Control node, bool enabled, string kind)
{
    public string Kind => kind;
    public Control Node => node;
    public StyleBoxFlat? Fill { get; } = node is ProgressBar gauge ? (StyleBoxFlat)gauge.GetThemeStylebox("fill") : null;
    public O2Pills? Pills { get; } = node is ProgressBar ? node.GetNodeOrNull<O2Pills>("Pills") : null;
    public List<HudWidget> Placements { get; } = new();
    public bool AnyArtwork { get; private set; }
    public bool AnyEnabled { get; private set; }
    public bool Native => Enabled && !Artwork;
    public string Style { get; private set; } = "";
    public HudPlate? Plate { get; private set; }
    public void ReleasePlate()
    {
        Plate?.Dispose();
        Plate = null;
    }
    public readonly HorizontalAlignment Alignment = node is Label text ? text.HorizontalAlignment : default;
    public readonly StringName Typeface = node.ThemeTypeVariation;
    public readonly Vector2 Design = node.Size;
    public readonly Vector2 OriginalAnchor = new(node.AnchorLeft, node.AnchorTop);
    public readonly Vector2 OriginalOffset = new(node.OffsetLeft, node.OffsetTop);
    public readonly Color OriginalColor = node switch
    {
        Label label => label.GetThemeColor("font_color"),
        ProgressBar bar => ((StyleBoxFlat)bar.GetThemeStylebox("fill")).BgColor,
        _ => Colors.White
    };
    private Color? color;
    private Vector2? center;
    private float scale = 1, alpha = 1;
    private Transform2D transform = Transform2D.Identity;
    private bool transformed;
    private bool builtin;
    public bool DefaultVisible { get; } = enabled;
    public bool Enabled { get; private set; } = enabled;
    public bool Original { get; private set; } = true;
    public Rect2 Source { get; private set; }
    public Rect2 Bounds { get; private set; }
    public bool Artwork { get; private set; }
    public Color Tint => new(color ?? Colors.White, alpha);
    public Color Ink(Color ink) => new(color ?? ink, alpha * ink.A);

    public void Read(Settings? settings)
    {
        Original = settings == null;
        string next = settings?.TryGetValue("style", out var style) == true ? style.AsString() : "";
        if (next != Style && node is Label label and not ScoreDifference)
            label.ThemeTypeVariation = next switch
            {
                "glass" => "HudGlass", "neon" => "HudNeon", "stripe" => "HudStripe", _ => Typeface
            };
        Style = next;
        builtin = settings?.TryGetValue("builtin", out var plain) == true && plain.AsBool();
        Enabled = settings?.TryGetValue("visible", out var show) == true ? show.AsBool() : DefaultVisible;
        center = settings?.TryGetValue("center", out var at) == true ? at.AsVector2() : null;
        color = settings?.TryGetValue("color", out var tint) == true ? tint.AsColor() : null;
        scale = settings?.TryGetValue("scale", out var size) == true ? size.AsSingle() / 100 : 1;
        alpha = settings?.TryGetValue("opacity", out var opacity) == true ? opacity.AsSingle() / 100 : 1;
        if (Style.Length != 0) (Plate ??= new()).Configure(Style, color, alpha);
        else ReleasePlate();
        if (node is HitErrorBar bar)
            bar.ShowMilliseconds(settings?.TryGetValue("show_ms", out var showMs) == true && showMs.AsBool());
        if (node is KeyFlow flow) flow.Configure(color, Style);
        if (node is KeyStrip strip) strip.Configure(color, Style);
        if (node is TrainingPanel stats)
            stats.Configure(color, Style, settings?.TryGetValue("metric", out var mode) == true ? mode.AsInt32() : 0);
        node.Visible = Enabled;
    }

    private (Vector2 Position, Vector2 Scale, Color Tint)? restingLabel;

    public void PulseLabel(float zoom, float lift, float opacity)
    {
        if (zoom == 1 && lift == 0 && opacity == 1)
        {
            RestoreLabel();
            return;
        }
        var original = restingLabel ??= (node.Position, node.Scale, node.Modulate);
        node.Scale = original.Scale * zoom;
        node.Position = original.Position + node.Size * original.Scale * new Vector2((1 - zoom) / 2, (1 - zoom) / 2 - lift);
        node.Modulate = new Color(original.Tint, original.Tint.A * opacity);
    }

    private void RestoreLabel()
    {
        if (restingLabel is not { } original) return;
        node.Position = original.Position;
        node.Scale = original.Scale;
        node.Modulate = original.Tint;
        restingLabel = null;
    }

    public void Restore(Vector2 area)
    {
        RestoreLabel();
        AnyArtwork = Artwork = false;
        if (Original && node is not ScoreDifference) return;
        node.Scale = Vector2.One;
        node.Position = area * OriginalAnchor + OriginalOffset;
        node.Modulate = Colors.White;
        if (color.HasValue) Paint(OriginalColor);
        if (node is Label label and not ScoreDifference) label.HorizontalAlignment = Alignment;
    }

    public void UseArtwork(Rect2 box)
    {
        if (!box.HasArea() || !box.Position.IsFinite() || !box.Size.IsFinite()) return;
        foreach (var item in Placements)
        {
            if (item.builtin) continue;
            item.Artwork = true;
            item.Source = box;
            AnyArtwork |= item.Enabled;
        }
    }

    public void RefreshGroup()
    {
        AnyEnabled = false;
        foreach (var item in Placements) AnyEnabled |= item.Enabled;
    }

    public bool Show(bool visible, bool useArtwork = true)
    {
        bool any = false;
        foreach (var item in Placements)
        {
            bool show = visible && item.Enabled && !(useArtwork && item.Artwork);
            if (item.Node.Visible != show) item.Node.Visible = show;
            any |= show;
        }
        return any;
    }

    public void Text(string value)
    {
        foreach (var item in Placements)
            if (item.Native) ((Label)item.Node).Text = value;
    }

    // Only the flexible left-column elements opt in. A manual placement or
    // explicit scale always uses its full reference width.
    public void FitWidth(float edge, float minimum)
    {
        float width = Anchored && scale == 1
            ? Math.Clamp(edge - OriginalOffset.X - 20, Math.Min(Design.X, minimum), Design.X)
            : Design.X;
        if (node.Size.X != width) node.Size = new(width, node.Size.Y);
    }

    public bool Anchored => !center.HasValue;
    public float Scale => scale;
    public Rect2 Reference => Artwork ? Source : new(node.Position, node.Size * node.Scale);

    public void Arrange(Vector2 area, Vector2? anchor)
    {
        Source = Reference;
        float zoom = scale;
        if (!Original && Source.HasArea())
            zoom = Math.Min(zoom, Math.Min(area.X / Source.Size.X, area.Y / Source.Size.Y));
        Vector2 target = center is { } point ? area * point : anchor ?? Source.GetCenter();
        Vector2 size = Source.Size * zoom;
        Vector2 position = target - size / 2;
        if (anchor.HasValue || center.HasValue || !Mathf.IsEqualApprox(zoom, 1))
            position = position.Clamp(Vector2.Zero, (area - size).Max(Vector2.Zero));
        Bounds = new(position, size);
        transformed = anchor.HasValue || center.HasValue || !Mathf.IsEqualApprox(zoom, 1);
        transform = new Transform2D(0, Vector2.One * zoom, 0, position - Source.Position * zoom);
        if (node is Label label and not ScoreDifference)
            label.HorizontalAlignment = Style.Length == 0 ? Alignment : HorizontalAlignment.Center;
        if (Original && !anchor.HasValue) return;
        // Native fallback for judgement families which lack a matching skin sprite.
        node.Scale *= zoom;
        node.Position = Bounds.GetCenter() - node.Size * node.Scale * .5f;
        node.Modulate = node is TextureRect ? Tint : new Color(1, 1, 1, alpha);
        if (color.HasValue) Paint(color.Value);
    }

    public Rect2 Map(Rect2 box) => transformed ? transform * box : box;

    // Compose the local animation around this placement's centre. Do not
    // resize the font or change the bounds used by the HUD editor.
    public void BeginPulse(CanvasItem canvas, float zoom, float lift = 0)
    {
        var offset = Source.GetCenter() * (1 - zoom) - new Vector2(0, Source.Size.Y * lift);
        canvas.DrawSetTransformMatrix(transform * new Transform2D(0, Vector2.One * zoom, 0, offset));
    }

    public void Begin(CanvasItem canvas)
    {
        if (transformed) canvas.DrawSetTransformMatrix(transform);
    }

    public void End(CanvasItem canvas, bool pulse = false)
    {
        if (transformed || pulse) canvas.DrawSetTransformMatrix(Transform2D.Identity);
    }

    private void Paint(Color value)
    {
        if (node is Label label) label.AddThemeColorOverride("font_color", value);
        if (node is ProgressBar bar) ((StyleBoxFlat)bar.GetThemeStylebox("fill")).BgColor = value;
    }
}
