using Godot;

namespace YokkoNeko.Gameplay;

// The built-in and mania clocks share geometry. Deck skins can supply their own meter.
internal sealed class SongProgress
{
    private float singleDigit, fullAccuracy;

    private static float TextWidth(Label label, string text) =>
        label.GetThemeFont("font").GetStringSize(text, fontSize: label.GetThemeFontSize("font_size")).X
        + label.GetThemeStylebox("normal").ContentMarginRight;

    // Keep the fallback label's editor handle from covering the clock.
    public static void FitLabel(Label label) =>
        label.Size = new(Mathf.Ceil(TextWidth(label, "100.00%")), label.Size.Y);

    public void Arrange(PlayField field, HudLayout widgets, bool mania)
    {
        var accuracy = widgets.Accuracy;
        var box = accuracy.Bounds;
        float diameter = Mathf.Clamp(box.Size.Y * 1.18f, 20, 30);
        float gap = diameter * .38f;
        // Only the integer digit count changes the width. Measure the three
        // possible runs here, never shape text or redo layout during gameplay.
        var label = (Label)accuracy.Node;
        float Left(string text)
        {
            if (accuracy.Artwork) return box.End.X - field.AccuracyWidth(text) * accuracy.Scale;
            if (accuracy.Style.Length != 0) return box.Position.X;
            return box.End.X - TextWidth(label, text) * label.Scale.X;
        }
        float left = Mathf.Min(Left("98.65%"), box.Position.X + gap - 2);
        singleDigit = Left("0.00%") - left;
        fullAccuracy = Left("100.00%") - left;
        float x = left - gap - diameter;
        if (x + fullAccuracy < 0)
        {
            x = box.End.X + gap;
            singleDigit = fullAccuracy = 0;
        }
        float y = box.GetCenter().Y - diameter / 2;
        var score = widgets.Score.Bounds;
        if (score.Intersects(new Rect2(x, y, diameter, diameter))) y = score.End.Y + 2;
        var size = Vector2.One * diameter;
        var position = new Vector2(x, y).Clamp(Vector2.Zero, (field.Size - size).Max(Vector2.Zero));
        if (mania) widgets.Progress.UseArtwork(new(position, size));
        foreach (var item in widgets.Progress.Placements)
        {
            if (item.Artwork) continue;
            item.Node.Size = size;
            item.Node.Position = position;
        }
    }

    public void Draw(CanvasItem canvas, HudWidget progress, float fraction, int length, bool deck)
    {
        foreach (var item in progress.Placements)
        {
            if (!item.Enabled || (deck && item.Artwork)) continue;
            var center = item.Bounds.GetCenter();
            if (item.Anchored)
                center.X += length switch { 5 => singleDigit, 7 => fullAccuracy, _ => 0 };
            float radius = item.Bounds.Size.X / 2;
            float stroke = radius * .13f;
            var ink = item.Tint;
            canvas.DrawCircle(center, radius, new Color(.04f, .06f, .12f, ink.A * .45f), antialiased: true);
            if (fraction > 0)
            {
                const float start = -Mathf.Pi / 2;
                float fill = radius - stroke;
                canvas.DrawArc(center, fill / 2, start, start + Mathf.Tau * fraction,
                    2 + Mathf.CeilToInt(fraction * 48), new Color(ink, ink.A * .68f), fill, true);
            }
            canvas.DrawCircle(center, radius - stroke / 2, ink, false, stroke, true);
            canvas.DrawCircle(center, stroke, ink, antialiased: true);
        }
    }
}
