using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// A second view of the same receptor state, including replay and scratch lanes.
public partial class KeyStrip : Control
{
    private static readonly Color Ink = new("121527"), Paper = new("f8f7ff"), Accent = new("ff95bd");
    private readonly StyleBoxFlat idle = Cap(new Color(Ink, .79f), new Color(Paper, .36f));
    private readonly StyleBoxFlat active = Cap(Accent, Paper);
    private static StyleBoxFlat Cap(Color fill, Color edge) => new()
    {
        BgColor = fill, BorderColor = edge,
        CornerRadiusTopLeft = 7, CornerRadiusTopRight = 7, CornerRadiusBottomLeft = 7, CornerRadiusBottomRight = 7,
        BorderWidthBottom = 4, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1
    };
    private string[] names = [];
    private (string Name, int Pixels)[] captions = [];
    private int mask;
    private Color glyph = Ink, mark = Accent;
    private string style = "";

    internal void Configure(Color? tint, string look)
    {
        var color = tint ?? (look switch { "glass" => new Color("80eade"), "neon" => new Color("bd9cff"), _ => Accent });
        if (style == look && color == mark) return;
        style = look;
        mark = color;
        bool neon = style == "neon", stripe = style == "stripe";
        glyph = color.Luminance < .45f ? Paper : Ink;
        active.BgColor = color;
        active.BorderColor = neon ? color.Lerp(Paper, .72f) : Paper;
        idle.BgColor = look == "glass" ? new Color(color, .13f) : new Color(Ink, .79f);
        idle.BorderColor = neon ? new Color(color, .7f) : new Color(Paper, .36f);
        active.SetCornerRadiusAll(stripe ? 2 : 7);
        idle.SetCornerRadiusAll(stripe ? 2 : 7);
        active.ShadowColor = new Color(color, .72f);
        active.ShadowSize = neon ? 8 : 0;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && names.Length != 0) Measure();
    }

    public void Bind(string[] labels, int pressed = 0)
    {
        names = labels;
        mask = pressed;
        Measure();
    }

    private void Measure()
    {
        // Containers can bind a hidden strip before its first layout pass.
        if (Size.X <= 0)
        {
            captions = [];
            return;
        }
        if (captions.Length != names.Length) captions = new (string, int)[names.Length];
        var font = GetThemeDefaultFont();
        float step = Size.X / Math.Max(1, names.Length);
        float w = step - Math.Min(7, step * .1f);
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            int px = Math.Clamp((int)(w * .61f), 10, 30);
            if (name.Length > 1)
            {
                float width = font.GetStringSize(name, fontSize: px).X;
                if (width > w - 6) px = Math.Max(10, (int)(px * (w - 6) / width));
                if (px <= 10 && name.Length > 3) name = name == "SPACE" ? "" : name[..1];
            }
            captions[i] = (name, px);
        }
        QueueRedraw();
    }

    internal void Present(PlayFrame frame)
    {
        int pressed = 0;
        for (int i = 0; i < captions.Length; i++)
            if (frame.ReceptorLit(i)) pressed |= 1 << i;
        Present(pressed);
    }

    internal void Present(int pressed)
    {
        if (mask == pressed) return;
        mask = pressed;
        QueueRedraw();
    }

    public override void _Draw()
    {
        int count = captions.Length;
        if (count == 0 || Size.Y <= 4) return;
        var font = GetThemeDefaultFont();
        float step = Size.X / count, gap = Math.Min(7, step * .1f);
        float h = Math.Min(Size.Y, step * 1.3f);
        for (int i = 0; i < count; i++)
        {
            bool lit = (mask & (1 << i)) != 0;
            float x = i * step + gap / 2, y = (Size.Y - h) / 2 + (lit ? 3 : 0);
            float w = step - gap;
            DrawStyleBox(lit ? active : idle, new(x, y, w, h - 4));
            if (style == "stripe") DrawRect(new(x, y + h - 8, w, 4), lit ? Paper : mark);
            var (name, px) = captions[i];
            if (name.Length == 0)
            {
                DrawRect(new(x + 4, y + h / 2, w - 8, 2), lit ? glyph : Paper);
                continue;
            }
            DrawString(font, new(x, y + h / 2 + px * .34f - 3), name, HorizontalAlignment.Center, w, px, lit ? glyph : Paper);
        }
    }
}
