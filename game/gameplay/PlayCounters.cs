using System.Globalization;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Native labels and sprite digits share the same formatted values. A long run
// of identical judgements need not reshape the rating and accuracy each hit.
internal sealed class PlayCounters
{
    private static readonly Color[] Grades = [new("87fff1"), new("80ccff"), new("ffcb64"),
        new("c6a3ff"), new("ff985f"), new("ff7699")];
    internal static Color GradeColor(Grade value) => Grades[(int)value];
    private long score;
    private int combo;
    private double accuracy;
    private Grade grade;
    private string rating = "";
    private Label? defaultRating;
    private int ratingAlpha;
    public string Score { get; private set; } = "";
    public string Accuracy { get; private set; } = "";
    public string Combo { get; private set; } = "";

    // Centre labels cross the middle columns. Only the untouched native
    // layout gets this treatment. Edited widgets own their opacity.
    public void Arrange(HudLayout widgets, bool custom)
    {
        if (widgets.Combo.Original)
            widgets.Combo.Node.Modulate = new Color(Colors.White, custom ? 1 : .72f);
        defaultRating = !custom && widgets.Rating.Original ? (Label)widgets.Rating.Node : null;
        ratingAlpha = 200;
        if (widgets.Rating.Original)
            widgets.Rating.Node.Modulate = new Color(Colors.White, custom ? 1 : ratingAlpha / 255f);
    }

    public void FadeRating(double elapsed)
    {
        if (defaultRating == null || !(elapsed >= 0 && elapsed < 440)) return;
        // Stay steady through streams. Keep bad results visible for longer.
        bool warning = grade >= Grade.Ok;
        float remaining = (float)((warning ? 440 : 290) - elapsed) / 160;
        float fade = Mathf.Clamp(remaining, 0, 1);
        int alpha = Mathf.RoundToInt((warning ? 244 : 200) * fade * fade * (3 - 2 * fade));
        if (ratingAlpha == alpha) return;
        ratingAlpha = alpha;
        defaultRating.Modulate = new Color(Colors.White, alpha / 255f);
    }

    public void Present(PlayField field, PlayFrame play, bool reset)
    {
        if (reset || score != play.DisplayScore)
        {
            score = play.DisplayScore;
            Score = score.ToString("D7", CultureInfo.InvariantCulture);
            field.Widgets.Score.Text(Score);
        }
        double value = play.Result.Accuracy;
        if (reset || accuracy != value)
        {
            accuracy = value;
            Accuracy = string.Create(CultureInfo.InvariantCulture, $"{value * 100:F2}%");
            field.Widgets.Accuracy.Text(Accuracy);
        }
        if (reset || combo != play.Result.Combo)
        {
            combo = play.Result.Combo;
            Combo = combo == 0 ? "" : combo.ToString(CultureInfo.InvariantCulture);
            field.Widgets.Combo.Text(Combo);
        }
        if (reset || rating != play.LastName || grade != play.LastGrade)
        {
            rating = play.LastName;
            grade = play.LastGrade;
            foreach (var item in field.Widgets.Rating.Placements)
            {
                if (!item.Enabled) continue;
                ((Label)item.Node).Text = rating;
                item.Node.SelfModulate = Grades[(int)grade];
            }
        }
    }
}
