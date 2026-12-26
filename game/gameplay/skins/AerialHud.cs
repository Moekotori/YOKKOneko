using System;
using Godot;

namespace YokkoNeko.Gameplay;

// The field stays clear outside the lanes except for the score and optional BGA.
internal sealed class AerialHud : BmsHud
{
    private static readonly string[] Hidden = ["Heading", "Version", "Modifiers", "Speed", "Retry", "Pause"];
    private readonly AerialStage stage;
    private readonly Font font;
    private readonly Color accuracyColor;
    private readonly bool[] visible = new bool[Hidden.Length];
    private float margin, header;
    public override bool ShowTopProgress => false;

    public AerialHud(PlayField field, AerialStage stage) : base(field)
    {
        this.stage = stage;
        font = field.Score.GetThemeFont("font");
        accuracyColor = field.Accuracy.GetThemeColor("font_color");
        field.Accuracy.AddThemeColorOverride("font_color", AerialStage.Pink);
        for (int i = 0; i < Hidden.Length; i++) visible[i] = Widget(Hidden[i]).Visible;
    }

    public override void Activate()
    {
        foreach (string name in Hidden) Widget(name).Hide();
    }

    // Touch the score to pause. Never steal touches from the outer scratch lane.
    public override bool PauseAt(Vector2 screenPoint, float right)
    {
        var score = field.Score;
        if (!score.Visible || (field.GetGlobalTransformWithCanvas().AffineInverse() * screenPoint).X <= right)
            return false;
        return new Rect2(Vector2.Zero, score.Size).HasPoint(score.GetGlobalTransformWithCanvas().AffineInverse() * screenPoint);
    }

    public override void Restore()
    {
        for (int i = 0; i < Hidden.Length; i++) Widget(Hidden[i]).Visible = visible[i];
        field.Accuracy.AddThemeColorOverride("font_color", accuracyColor);
        base.Restore();
    }

    public override void Arrange(float left, float right, float hit)
    {
        var size = field.Size;
        margin = Math.Min(42, left * .1f);
        float room = Math.Max(0, left - 2 * margin);
        header = Math.Clamp(room / 420, .32f, .68f);
        float edge = size.X - margin;
        Place("Score", edge, 35 + 13 * header, header, true);
        Place("Accuracy", edge, 35 + 108 * header, header, true);
        Place("Timing", edge, size.Y - 175, Math.Clamp(room / 480, .32f, .9f), true);
        float width = Math.Min(room, size.Y * .74f);
        BgaFrame = width < 160 ? default : new(right + (size.X - right - width) / 2,
            (size.Y - width * .75f) / 2, width, width * .75f);
    }

    public override void Draw(float left, float right, double progress)
    {
        if (left < 170) return;
        float y = 35;
        float end = field.Size.X - margin;
        int fs = Math.Max(11, (int)(21 * header));
        var pink = AerialStage.Pink;
        stage.Star(end - 10 * header, y, 14 * header, pink);
        field.DrawString(font, new(end - 164 * header, y + fs * .35f),
            "S C O R E", HorizontalAlignment.Right, 130 * header, fs, pink);
        var rule = new Color(pink, .43f);
        field.DrawLine(new(end - 243 * header, y), new(end - 154 * header, y), rule, 1.5f);
    }
}
