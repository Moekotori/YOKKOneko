using System;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// A single reusable instance buffer for the rounded ticks. The
// two rows of each 2D transform are followed by its unpremultiplied colour.
internal sealed class HitErrorTicks : IDisposable
{
    private const int MaxQuads = HitTimings.Capacity, Stride = 12;
    private readonly float[] buffer = new float[MaxQuads * Stride];
    private readonly QuadMesh quad = new() { Size = Vector2.One };
    private readonly MultiMesh mesh;
    private readonly Rid meshRid;
    private int visible = -1;

    public HitErrorTicks()
    {
        mesh = new()
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
            UseColors = true, Mesh = quad, InstanceCount = MaxQuads, VisibleInstanceCount = 0
        };
        meshRid = mesh.GetRid();
    }

    public void Fit(float width) => mesh.CustomAabb = new(0, 0, -1, width, HitErrorBar.MarksHeight, 2);

    public void Set(int index, float x, float y, float end, float radius, Color color)
    {
        int at = index * Stride;
        buffer[at] = radius * 2;
        buffer[at + 3] = x;
        buffer[at + 5] = Math.Abs(end - y);
        buffer[at + 7] = (end + y) / 2;
        buffer[at + 8] = color.R;
        buffer[at + 9] = color.G;
        buffer[at + 10] = color.B;
        buffer[at + 11] = color.A;
    }

    public void Draw(CanvasItem canvas, int count, Texture2D texture)
    {
        // Prime the renderer on the rail's first draw with zero visible ticks.
        // Later empty draws only need Godot to discard the old canvas commands.
        if (count == 0 && visible >= 0) return;
        if (visible != count)
        {
            visible = count;
            mesh.VisibleInstanceCount = count;
        }
        RenderingServer.MultimeshSetBuffer(meshRid, buffer);
        canvas.DrawMultimesh(mesh, texture);
    }

    public void Dispose()
    {
        mesh.Dispose();
        quad.Dispose();
    }
}
