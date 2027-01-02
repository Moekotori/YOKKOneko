using System;
using Godot;

namespace YokkoNeko.Gameplay;

// One strip per chart. The GPU draws both halves using a single moving cursor.
public partial class DanGraph : Control
{
    private static readonly StringName Cursor = new("cursor");
    private TextureRect plot = null!;
    private ReadOnlyMemory<byte> source;
    private int lastPixel = -1;
    private UInt128 markers;

    public override void _Ready() => plot = GetNode<TextureRect>("Density");

    internal void Bind(ReadOnlyMemory<byte> density)
    {
        if (source.Equals(density)) return;
        source = density;
        if (density.IsEmpty) { plot.Texture = null; return; }
        var input = density.Span;
        var strip = new byte[input.Length];
        // Soften single empty bins on short charts, preserving breaks and peaks.
        for (int i = 0; i < strip.Length; ++i)
            strip[i] = (byte)((input[Math.Max(0, i - 1)] + 4 * input[i] + input[Math.Min(i + 1, strip.Length - 1)]) / 6);
        using var image = Image.CreateFromData(strip.Length, 1, false, Image.Format.L8, strip);
        plot.Texture = ImageTexture.CreateFromImage(image);
    }

    internal void Present(double progress, UInt128 next)
    {
        int pixel = (int)Math.Round(progress * 496);
        if (pixel != lastPixel)
        {
            lastPixel = pixel;
            plot.SetInstanceShaderParameter(Cursor, pixel / 496f);
        }
        if (markers == next) return;
        markers = next;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < 128; ++i)
        {
            if ((markers & (UInt128.One << i)) == 0) continue;
            float x = (i + .5f) * Size.X / 128;
            DrawLine(new(x, 5), new(x, Size.Y), new Color("ff7377ab"), 1.5f, true);
            DrawCircle(new(x, 5), 2.7f, new Color("ff666a"), true, -1, true);
        }
    }
}
