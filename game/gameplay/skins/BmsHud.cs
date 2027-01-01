using System.Collections.Generic;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Borrow the scene widgets only for the lifetime of a skin.
internal abstract class BmsHud
{
    protected readonly PlayField field;
    private readonly Dictionary<string, (Control Node, Vector2 Offset, Vector2 Scale)> controls = new();
    public Rect2 Background { get; protected set; }
    public Rect2 BgaFrame { get; protected set; }
    public virtual Rect2 DisplayBounds => BgaFrame.HasArea() ? BgaFrame : Background;
    public virtual Rect2 ReadoutBounds => default;
    public virtual Rect2 ProgressBounds(HudWidget time) => time.Bounds;
    protected HudLayout Widgets => this.field.Widgets;
    protected float Unit => this.field.Size.Y / 1080;

    protected BmsHud(PlayField field)
    {
        this.field = field;
        foreach (string name in new[] { "Score", "Accuracy", "Ceiling", "Timing" })
        {
            var c = field.GetNode<Control>(name);
            controls.Add(name, (c, new(c.OffsetLeft, c.OffsetTop), c.Scale));
        }
    }

    public abstract void Arrange(float left, float right, float hit);
    public virtual void DrawBackdrop(CanvasItem canvas, float left, float right) { }
    public virtual void DrawBgaTrim(Control picture) { }
    public virtual void Readouts(PlayFrame? play) { }
    public abstract void Gauges(float health, float progress, bool showHealth);
    public abstract bool HasRating(PlayFrame play);
    public abstract void Result(string combo, string name, Grade grade, BmsMotion motion, bool native);

    public virtual void Restore()
    {
        foreach (var (c, offset, scale) in controls.Values)
        {
            c.Scale = scale;
            c.Position = offset + field.Size * new Vector2(c.AnchorLeft, c.AnchorTop);
        }
    }

    protected void PlaceScore(float edge, float top, float scale)
    {
        Place("Score", edge, top, scale, true);
        top += field.Score.Size.Y * scale;
        Place("Accuracy", edge, top, scale, true);
        Place("Ceiling", edge, top + field.Accuracy.Size.Y * scale, scale, true);
    }

    protected void Place(string name, float x, float y, float scale, bool right = false)
    {
        var c = controls[name].Node;
        c.Scale = Vector2.One * scale;
        c.Position = new(right ? x - c.Size.X * scale : x, y);
    }
}
