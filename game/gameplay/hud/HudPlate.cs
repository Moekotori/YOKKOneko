using System;
using Godot;

namespace YokkoNeko.Gameplay;

// Painted below both the original skin artwork and the native controls. All
// colour resources are retained between draws and shared by identical frames.
internal sealed class HudPlate : IDisposable
{
    private readonly StyleBoxFlat box = new();
    private string style = "";
    private Color accent;
    private float alpha;

    public void Configure(string look, Color? tint, float opacity)
    {
        var ink = tint ?? new Color(look switch { "glass" => "80eade", "neon" => "bd9cff", _ => "ff88b6" });
        if (style == look && accent == ink && alpha == opacity) return;
        style = look;
        accent = ink;
        alpha = opacity;
        bool neon = style == "neon", stripe = style == "stripe";
        box.SetCornerRadiusAll(stripe ? 4 : neon ? 11 : 18);
        box.BgColor = new Color(new Color("0d1024").Lerp(ink, stripe ? .15f : .055f),
            opacity * (neon ? .77f : stripe ? .93f : .72f));
        box.SetBorderWidthAll(stripe ? 0 : neon ? 2 : 1);
        box.BorderColor = new Color(neon ? ink : Colors.White, opacity * (neon ? .9f : .28f));
        box.ShadowSize = neon ? 11 : 6;
        box.ShadowOffset = new(0, neon ? 0 : 3);
        box.ShadowColor = new Color(neon ? ink : Colors.Black, opacity * (neon ? .38f : .28f));
    }

    public void Draw(CanvasItem canvas, Rect2 bounds)
    {
        if (!bounds.HasArea()) return;
        float d = Math.Clamp(Math.Min(bounds.Size.X, bounds.Size.Y) * .12f, 3, 10);
        var plate = bounds.GrowIndividual(d, d * .49f, d, d * .49f);
        canvas.DrawStyleBox(box, plate);
        var p = plate.Position;
        var end = plate.End;
        var ink = new Color(accent, alpha);
        if (style == "glass")
        {
            float x = p.X + d * 1.25f;
            float height = plate.Size.Y;
            canvas.DrawLine(new(x, p.Y + height * .29f), new(x, end.Y - height * .29f), ink, 3, true);
        }
        else if (style == "stripe")
        {
            float size = Math.Min(plate.Size.X * .18f, 48);
            canvas.DrawRect(new(p.X, p.Y, d * .62f, plate.Size.Y), ink);
            canvas.DrawRect(new(end.X - size - 12, end.Y - 3, size, 3), ink);
            canvas.DrawRect(new(end.X - 8, end.Y - 3, 7, 3), new Color(Colors.White, alpha * .86f));
        }
        else
        {
            var at = new Vector2(end.X - Math.Min(26, plate.Size.X / 4), p.Y);
            canvas.DrawLine(at - new Vector2(9, 0), at + new Vector2(9, 0), new Color(Colors.White, alpha), 2, true);
            canvas.DrawLine(at - new Vector2(0, 6), at + new Vector2(0, 6), new Color(Colors.White, alpha), 2, true);
        }
    }

    public void Dispose() => box.Dispose();
}
