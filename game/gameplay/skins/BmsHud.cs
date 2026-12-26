using System.Collections.Generic;
using Godot;

namespace YokkoNeko.Gameplay;

// Borrow the scene widgets only for the lifetime of a skin.
internal abstract class BmsHud
{
    protected readonly PlayField field;
    private readonly Dictionary<string, (Control Node, Vector2 Offset, Vector2 Scale)> controls = new();
    public Rect2 Background { get; protected set; }
    public Rect2 BgaFrame { get; protected set; }
    public virtual bool ShowTopProgress => !Background.HasArea();

    protected BmsHud(PlayField field)
    {
        this.field = field;
        foreach (string name in new[] { "Heading", "Version", "Modifiers", "Score", "Accuracy", "Speed", "Retry", "Pause", "Timing" })
        {
            var c = field.GetNode<Control>(name);
            controls.Add(name, (c, new(c.OffsetLeft, c.OffsetTop), c.Scale));
        }
    }

    public virtual void Activate() { }
    public virtual bool PauseAt(Vector2 screenPoint, float right) => false;
    public abstract void Arrange(float left, float right, float hit);
    public abstract void Draw(float left, float right, double progress);

    public virtual void Restore()
    {
        foreach (var (c, offset, scale) in controls.Values)
        {
            c.Scale = scale;
            c.Position = offset + field.Size * new Vector2(c.AnchorLeft, c.AnchorTop);
        }
    }

    protected Control Widget(string name) => controls[name].Node;

    protected void Place(string name, float x, float y, float scale, bool right = false)
    {
        var c = controls[name].Node;
        c.Scale = Vector2.One * scale;
        c.Position = new(right ? x - c.Size.X * scale : x, y);
    }
}
