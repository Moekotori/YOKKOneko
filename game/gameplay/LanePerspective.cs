using System;
using Godot;

namespace YokkoNeko.Gameplay;

// Project the completed lane layer so tiled holds, masks, animations and replay
// marks all follow the same edges. Vertical distances stay in scroll pixels.
internal sealed class LanePerspective(Control host, Control lanes)
{
    private SubViewport? buffer;
    private TextureRect? output;
    public Vector2 Width { get; private set; } = Vector2.Right;

    // UV.y is measured over the visible part of the stage, even after HUD zoom.
    public void Arrange(int tilt, float center, float line, bool reverse, float margin = float.PositiveInfinity)
    {
        Vector2 size = host.Size;
        if (tilt == 0 || size.X <= 0 || size.Y <= 0)
        {
            Clear();
            return;
        }
        float far = 1 - tilt / 100f;
        float slope = (1 - far) * size.Y / Math.Max(1, reverse ? size.Y - line : line);
        Width = reverse ? new(far + slope, -slope) : new(far, slope);

        if (buffer == null)
        {
            buffer = new SubViewport
            {
                Name = "LaneBuffer", TransparentBg = true, Disable3D = true, GuiDisableInput = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once
            };
            host.AddChild(buffer);
            output = new TextureRect
            {
                Name = "ProjectedLanes", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore, ShowBehindParent = lanes.ShowBehindParent,
                Texture = buffer.GetTexture(), TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://gameplay/lane_perspective.gdshader") }
            };
            host.AddChild(output);
            lanes.Reparent(buffer, false);
            lanes.Draw += Refresh;
        }
        // Default lanes have bounded overdraw. Imported stage art can be full screen.
        float left = Math.Max(0, center - margin);
        size.X = Math.Min(size.X, center + margin) - left;
        output!.Position = new(left, 0);
        output.Size = size;
        Resize();
        var material = (ShaderMaterial)output.Material;
        material.SetShaderParameter("axis", (center - left) / size.X);
        material.SetShaderParameter("lane_width", Width);
    }

    // Resolution changes can leave the logical layout untouched.
    public void Resize()
    {
        if (buffer == null || output == null) return;
        var size = output.Size;
        var pixels = (size * host.GetViewportTransform().Scale.Abs()).Ceil().Clamp(Vector2.One * 2, Vector2.One * 4096);
        buffer.Size = (Vector2I)pixels;
        var scale = pixels / size;
        buffer.CanvasTransform = new(new(scale.X, 0), new(0, scale.Y), new(-output.Position.X * scale.X, 0));
        Refresh();
    }

    public float Unproject(float offset, float y) => offset / Math.Min(1, Width.X + Width.Y * y);

    private void Refresh() => buffer!.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

    public void Clear()
    {
        if (buffer == null) return;
        Width = Vector2.Right;
        lanes.Draw -= Refresh;
        lanes.Reparent(host, false);
        output!.Hide();
        output.QueueFree();
        buffer.QueueFree();
        output = null;
        buffer = null;
    }
}
