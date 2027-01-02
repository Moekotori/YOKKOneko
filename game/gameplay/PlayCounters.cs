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
    private readonly JudgementFeedback feedback = new();
    private string outgoing = "";
    public bool RatingVisible { get; private set; }
    public string Score { get; private set; } = "";
    public string Accuracy { get; private set; } = "";
    public string Combo { get; private set; } = "";

    // Centre labels cross the middle columns. Only the untouched native
    // layout gets this treatment. Edited widgets own their opacity.
    public void Arrange(HudLayout widgets, bool custom)
    {
        if (widgets.Combo.Original)
            widgets.Combo.Node.Modulate = new Color(Colors.White, custom ? 1 : .72f);
        if (widgets.Rating.Original)
            widgets.Rating.Node.Modulate = new Color(Colors.White, custom ? 1 : .86f);
    }

    private static Color RatingColor(string text, Grade fallback) => text switch
    {
        "PERFECT" or "BEST" or "KOOL" => new Color(0xffde83ffu),
        "GREAT" => new Color(0x77c4ffffu),
        "COOL" => new Color(0x5bedd7ffu),
        "GOOD" => new Color(0xc3a7ffffu),
        "BAD" or "OKAY" => new Color(0xffa16bffu),
        "MISS" or "FAIL" or "DROP" or "MINE" => new Color(0xff6b89ffu),
        _ => GradeColor(fallback)
    };

    private void SetRating(HudWidget widget, string name, Grade value, bool reset, bool deck)
    {
        if (!reset && name == rating && grade == value) return;
        rating = name;
        grade = value;
        var color = deck ? GradeColor(grade) : RatingColor(name, grade);
        foreach (var item in widget.Placements)
        {
            if (!item.Enabled) continue;
            ((Label)item.Node).Text = name;
            item.Node.SelfModulate = color;
        }
    }

    public void Animate(HudLayout widgets, double now, bool artwork, bool reset, float tickZoom)
    {
        var motion = feedback.Sample(now);
        SetRating(widgets.Rating, motion.Text, motion.Grade, reset, false);
        RatingVisible = motion.Opacity > 0;
        if (widgets.Rating.Show(RatingVisible, artwork))
            foreach (var item in widgets.Rating.Placements)
                if (item.Enabled && !(artwork && item.Artwork))
                    item.PulseLabel(motion.RatingScale, motion.RatingLift, motion.Opacity);

        bool falling = outgoing.Length > 0;
        if (falling && motion.Fall >= 1)
        {
            outgoing = "";
            widgets.Combo.Text(Combo);
            falling = false;
        }
        foreach (var item in widgets.Combo.Placements)
        {
            if (!item.Native) continue;
            if (falling)
            {
                float t = motion.Fall;
                item.PulseLabel(1 - .19f * t, -.16f * t, 1 - t * t,
                    Colors.White.Lerp(GradeColor(Grade.Miss), Mathf.Min(1, t * 4)));
            }
            else item.PulseLabel(tickZoom > 1 ? Mathf.Max(tickZoom, motion.ComboScale) : motion.ComboScale,
                motion.ComboLift, 1);
        }
    }

    public void Present(HudLayout widgets, PlayFrame play, bool reset, bool deck, bool hit)
    {
        if (reset || score != play.DisplayScore)
        {
            score = play.DisplayScore;
            Score = score.ToString("D7", CultureInfo.InvariantCulture);
            widgets.Score.Text(Score);
        }
        double value = play.Result.Accuracy;
        if (reset || accuracy != value)
        {
            accuracy = value;
            Accuracy = string.Create(CultureInfo.InvariantCulture, $"{value * 100:F2}%");
            widgets.Accuracy.Text(Accuracy);
        }
        if (reset || combo != play.Result.Combo)
        {
            combo = play.Result.Combo;
            outgoing = !deck && !reset && combo == 0 ? Combo : "";
            Combo = combo == 0 ? "" : combo.ToString(CultureInfo.InvariantCulture);
            widgets.Combo.Text(outgoing.Length > 0 ? outgoing : Combo);
        }
        if (deck) SetRating(widgets.Rating, play.LastName, play.LastGrade, reset, true);
        else if (hit || reset)
        {
            double at = play.Keys.NowMs - (play.JudgementTimeMs - play.LastHitMs) / play.Rate;
            feedback.Update(at, play.Result, play.Rules, play.LastGrade, play.LastName, reset);
        }
    }
}
