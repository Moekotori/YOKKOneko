using System.Text;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// Render into an unparented item to populate Godot's own font atlas, including
// variable-font variants, viewport oversampling and the labels' actual outlines.
// No text is shown and no textures or resource handles are retained here.
internal static class CounterGlyphs
{
    private const string Digits = "0123456789";

    internal static void Prepare(HudLayout layout, JudgementRules rules)
    {
        var item = RenderingServer.CanvasItemCreate();
        try
        {
            Draw(item, layout.Score, Digits);
            Draw(item, layout.Combo, Digits);
            Draw(item, layout.Accuracy, Digits + ".%");
            Draw(item, layout.Ceiling, Digits + ".%");
            if (!layout.Rating.AnyEnabled) return;
            var names = new StringBuilder();
            for (var grade = Grade.Perfect; grade <= Grade.Miss; grade++)
                names.Append(rules.GradeName(grade)).Append(' ');
            Draw(item, layout.Rating, names.ToString());
        }
        finally { RenderingServer.FreeRid(item); }
    }

    private static void Draw(Rid item, HudWidget group, string text)
    {
        foreach (var placement in group.Placements)
        {
            if (!placement.Native || placement.Node is not Label label) continue;
            var font = label.GetThemeFont("font");
            int size = label.GetThemeFontSize("font_size");
            int outline = label.GetThemeConstant("outline_size");
            float scale = label.GetViewport().GetOversampling();
            if (outline > 0)
                font.DrawStringOutline(item, Vector2.Zero, text, fontSize: size, size: outline, oversampling: scale);
            font.DrawString(item, Vector2.Zero, text, fontSize: size, oversampling: scale);
        }
    }
}
