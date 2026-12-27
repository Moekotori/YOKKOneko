using System;
using System.Globalization;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Optional training widgets retain display values only. Never hold a live
// PlayFrame across a draw or send it to another thread.
public abstract partial class TrainingPanel : Control
{
    protected static readonly Color Paper = new("f7f7ff"), Soft = new("c4c9dc"),
        Mint = new("78edcf"), Rose = new("ff91b5"), Rail = new("8894b344");
    protected Color Accent { get; private set; } = Mint;
    protected static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private Font body = null!, digits = null!;
    private bool outline;
    private double last = double.NegativeInfinity;

    public override void _Ready()
    {
        body = GetThemeDefaultFont();
        digits = GetThemeFont("font", "HudDigits");
    }

    internal virtual void Configure(Color? color, string style, int metric)
    {
        Accent = color ?? (style switch { "stripe" => Rose, "neon" => new Color("c4a6ff"), _ => Mint });
        outline = style.Length == 0;
        QueueRedraw();
    }

    internal void Present(PlayFrame? frame, int keys, bool reset)
    {
        double now = frame?.Keys.NowMs ?? 0;
        if (!reset && now >= last && now - last < IntervalMs) return;
        last = now;
        if (Refresh(frame, keys, reset) || reset) QueueRedraw();
    }

    protected virtual int IntervalMs => 80;
    protected abstract bool Refresh(PlayFrame? frame, int keys, bool reset);

    protected void Text(string text, float x, float baseline, float width, int px, Color color,
        HorizontalAlignment align = HorizontalAlignment.Left, bool label = false)
    {
        var font = label ? body : digits;
        var pos = new Vector2(x, baseline);
        if (outline) DrawStringOutline(font, pos, text, align, width, px, 4, new Color("111329cc"));
        DrawString(font, pos, text, align, width, px, color);
    }

    protected void Legend(string id, float x, float y, float width, Color color,
        HorizontalAlignment align = HorizontalAlignment.Left) =>
        Text(Tr(id), x, y, width, 16, color, align, true);

    protected static string Signed(double value) => value.ToString("+0.0;-0.0;0.0", Culture);
    protected static string Percent(double value) => (value * 100).ToString("F2", Culture) + "%";
}
