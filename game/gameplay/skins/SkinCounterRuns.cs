using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// Group the three counters once per layout. A matching scorebar overlay can
// supply slots. Unmatched aspect ratios use the ordinary top-right stack.
internal readonly record struct SkinCounterRuns(SkinDigits Score, SkinDigits Accuracy, SkinDigits Combo)
{
    public static SkinCounterRuns Place(SkinHud hud, SkinTextures textures, HudLayout? widgets,
        Vector2 size, float margin, Vector2 combo, ManiaPanels? panels, bool bottomPreview)
    {
        float unit = size.Y / 768;
        SkinDigits Run(bool accuracy)
        {
            float factor = accuracy ? hud.Counters?.AccuracyScale ?? .56f : hud.Counters?.ScoreScale ?? 1;
            float scale = factor * unit * 1.6f;
            if (panels != null)
            {
                var panel = accuracy ? panels.Accuracy : panels.Score;
                return new(hud.Score, new(panels.Right * unit, panel.Center * unit), scale, true,
                    panel.Height * unit, textures.Mania?.Score, panel.Width * unit);
            }
            if (textures.Mania?.Score is { } digits && widgets != null)
            {
                // Use the visible height, independent of the skin's export resolution.
                float heightLimit = accuracy ? 22 : 36;
                float widthLimit = Mathf.Min(size.X * .22f, accuracy ? 166 : 224);
                return new(hud.Score, new(size.X - margin, accuracy ? 85 : 46),
                    heightLimit / digits.Height, true, heightLimit, digits, widthLimit);
            }
            float height = accuracy ? widgets?.Accuracy.Design.Y ?? size.Y / 36 : widgets?.Score.Design.Y ?? size.Y / 18;
            // Keep the score stack clear of the receptors in the narrow lane preview.
            float y = bottomPreview ? (accuracy ? .972f : .93f) : (accuracy ? .092f : .05f);
            return new(hud.Score, new(size.X - margin, size.Y * y), scale, true,
                height, textures.Mania?.Score, size.X * .24f);
        }
        return new(Run(false), Run(true), new(hud.Combo, combo, hud.OverlayScale * size.Y / 480, false));
    }

    public void Arrange(SkinTextures textures, HudLayout widgets)
    {
        Score.Arrange(textures, widgets.Score, "0756320");
        Accuracy.Arrange(textures, widgets.Accuracy, "98.65%");
        Combo.Arrange(textures, widgets.Combo, "128");
    }

    public void Draw(SkinField field, HudLayout? widgets, double time, string score, string accuracy,
        string combo, Color? comboTint, float zoom)
    {
        Score.Draw(field, field.Textures, score, time, widgets?.Score);
        Accuracy.Draw(field, field.Textures, accuracy, time, widgets?.Accuracy);
        var run = zoom == 1 ? Combo : Combo with { Scale = Combo.Scale * zoom };
        run.Draw(field, field.Textures, combo, time, widgets?.Combo, comboTint);
    }
}
