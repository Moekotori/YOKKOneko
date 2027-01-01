using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Gameplay.OrbitStage;

namespace YokkoNeko.Gameplay;

internal sealed class OrbitHud : BmsHud
{
    private readonly OrbitMonitor monitor;
    private readonly Font display;
    private readonly Color accuracyColor;
    private static readonly Color[] Grades = [Cyan, Ice, Amber, new("72ffc4"), new("ea93ff"), Red];
    private float unit;
    public override Rect2 DisplayBounds => monitor.DisplayBounds;
    public override Rect2 ReadoutBounds => monitor.ReadoutBounds;
    public override Rect2 ProgressBounds(HudWidget time) => time.Bounds.Grow(3 * Unit);

    public OrbitHud(PlayField target, OrbitStage stage) : base(target)
    {
        display = target.Score.GetThemeFont("font");
        accuracyColor = target.Accuracy.GetThemeColor("font_color");
        monitor = new(target, stage, display);
    }

    public override void Restore()
    {
        field.Accuracy.AddThemeColorOverride("font_color", accuracyColor);
        base.Restore();
    }

    public override void Arrange(float left, float right, float hit)
    {
        field.Accuracy.AddThemeColorOverride("font_color", Cyan);
        var bounds = field.PlayBounds;
        float width = right - left, mid = (right + left) / 2;
        float u = Math.Min(Unit, (bounds.End.Y - hit) / 179);
        var panel = monitor.Layout(left, right);
        Background = BgaFrame = panel;
        if (panel.HasArea())
        {
            var top = monitor.Header;
            float s = monitor.Scale;
            Place("Score", top.X - 224 * s, top.Y - 8 * s, .73f * s, true);
            Place("Accuracy", top.X, top.Y - 2 * s, 1.2f * s, true);
            Place("Ceiling", top.X, top.Y + 44 * s, .71f * s, true);
            Place("Timing", panel.GetCenter().X + 115 * s, panel.End.Y + 14 * s, .50f * s, true);
            Widgets.Progress.UseArtwork(monitor.Timeline);
        }
        else
        {
            float scale = Math.Clamp(Math.Max(left, field.Size.X - right) / 500, .36f, .72f);
            float edge = left > field.Size.X - right ? left - 16 : field.Size.X - 16;
            PlaceScore(edge, 22, scale);
            Place("Timing", edge, field.Size.Y - 162, scale, true);
            Widgets.Progress.UseArtwork(new(left + 12 * u, bounds.End.Y - 8 * u, width - 24 * u, 4 * u));
        }
        Widgets.Health.UseArtwork(new(left + 12 * u, bounds.End.Y - 35 * u, width - 24 * u, 19 * u));
        unit = Math.Min(Unit, width / 360);
        float y = Mathf.Lerp(bounds.Position.Y, hit, .68f);
        Widgets.Combo.UseArtwork(new(mid - 155 * unit, y - 100 * unit, 310 * unit, 96 * unit));
        Widgets.Rating.UseArtwork(new(mid - 160 * unit, y, 320 * unit, 58 * unit));
    }

    public override void DrawBackdrop(CanvasItem canvas, float left, float right) => monitor.Draw(canvas);
    public override void Readouts(PlayFrame? play) => monitor.Readouts(play);

    public override void Gauges(float health, float progress, bool showHealth)
    {
        foreach (var time in Widgets.Progress.Placements)
        {
            if (!time.Enabled || !time.Artwork) continue;
            var r = time.Bounds;
            float length = r.Size.X * progress;
            field.DrawRect(r, time.Ink(Steel));
            field.DrawRect(new(r.Position, new(length, r.Size.Y)), time.Ink(Cyan));
            field.DrawRect(new(r.Position.X + length - 2 * Unit, r.Position.Y - 3 * Unit, 4 * Unit, r.Size.Y + 6 * Unit),
                time.Ink(Ice));
        }
        if (!showHealth) return;
        foreach (var gauge in Widgets.Health.Placements)
        {
            if (!gauge.Enabled || !gauge.Artwork) continue;
            var box = gauge.Bounds;
            float segment = box.Size.X / 50;
            int lit = (int)Math.Round(health * 50);
            for (int i = 0; i < 50; i++)
            {
                var color = i >= lit ? new Color(0x283341ff) : health < .28f ? Red : i < 40 ? Cyan : Amber;
                var cell = new Rect2(box.Position.X + i * segment, box.Position.Y, segment * .83f, box.Size.Y);
                field.DrawRect(cell, gauge.Ink(color));
                if (i < lit) field.DrawRect(new(cell.Position, new(cell.Size.X, cell.Size.Y * .16f)), gauge.Ink(Ice));
            }
        }
    }

    public override bool HasRating(PlayFrame play) => Widgets.Rating.AnyArtwork;

    public override void Result(string combo, string name, Grade grade, BmsMotion motion, bool native)
    {
        foreach (var item in Widgets.Combo.Placements)
            if (item.Enabled && item.Artwork && combo.Length != 0)
                Text(item, combo, 82, Ice, motion.ComboScale);
        if (motion.Opacity <= 0 || name.Length == 0) return;
        foreach (var item in Widgets.Rating.Placements)
            if (item.Enabled && item.Artwork)
                Text(item, name, 43, new Color(Grades[(int)grade], motion.Opacity),
                    motion.RatingScale, motion.Lift, motion.Pulse);
    }

    private void Text(HudWidget item, string text, float size, Color color, float zoom, float lift = 0, float pulse = 0)
    {
        int pixels = Math.Max(8, (int)(Math.Min(size, 404f / text.Length) * unit));
        float w = item.Source.Size.X;
        var at = item.Source.GetCenter() + new Vector2(-w / 2, pixels * .33f);
        item.BeginPulse(field, zoom, lift);
        var ink = item.Ink(color);
        if (pulse > 0)
            field.DrawStringOutline(display, at, text, HorizontalAlignment.Center, w, pixels, 13,
                new Color(ink, ink.A * pulse * .19f));
        field.DrawStringOutline(display, at, text, HorizontalAlignment.Center, w, pixels, 8, new Color(Black, ink.A));
        field.DrawString(display, at, text, HorizontalAlignment.Center, w, pixels, ink);
        item.End(field, pulse: true);
    }
}
