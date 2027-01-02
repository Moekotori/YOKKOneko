using System;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// Lift is measured in label heights. Both motions stay inside the space
// reserved by HudLayout and leave the editor's resting bounds untouched.
internal readonly record struct FeedbackPose(Grade Grade, string Text, float Pulse, float Settle,
    float Rise, float Opacity, float Fall, float Restart)
{
    public float ComboScale => 1 + .13f * Pulse - .018f * Settle - .13f * Restart;
    public float ComboLift => .05f * Pulse - .04f * Restart;
    public float RatingScale => 1 + .074f * Pulse - .11f * Rise - .045f * (1 - Opacity);
    public float RatingLift => -.105f * Rise + .065f * (1 - Opacity);
}

// Pure presentation state. Times are playback milliseconds, not render deltas.
internal sealed class JudgementFeedback
{
    private Result previous;
    private double last = double.NegativeInfinity, until, changed, pulseAt, broken = double.NegativeInfinity;
    private double restarted = double.NegativeInfinity;
    private float strength, carry;
    private (Grade Grade, string Text) shown, latest;

    public void Update(double at, in Result result, JudgementRules rules, Grade grade, string name, bool reset)
    {
        if (reset || at < last || result.Count < previous.Count)
        {
            last = until = broken = restarted = double.NegativeInfinity;
            strength = carry = 0;
            shown = latest = default;
            previous = result;
        }
        if (!double.IsFinite(at) || name.Length == 0)
        {
            previous = result;
            return;
        }

        // A snapshot may contain an entire chord. Inspect the six counter deltas,
        // not just the last lane, without interpreting offsets or scoring again.
        if (result.HoldDrops > previous.HoldDrops)
            (grade, name) = (Grade.Miss, "DROP");
        else if (result.MineHits > previous.MineHits && rules.Family is JudgeFamily.Etterna or JudgeFamily.StepMania)
            (grade, name) = (Grade.Miss, "MINE");
        else
            for (var g = Grade.Miss; g > grade; g--)
                if (result.Hits(g) > previous.Hits(g))
                {
                    (grade, name) = (g, rules.GradeName(g));
                    break;
                }

        if (previous.Combo > 0 && result.Combo == 0) broken = at;
        else if (previous.Combo == 0 && result.Combo > 0 && double.IsFinite(broken)) restarted = at;
        double gap = at - last;
        // If a busy frame bundled several rows, do not interpret the render
        // stall as a rest in an already dense stream.
        int hits = result.Judged - previous.Judged;
        previous = result;
        if (gap > 12)
        {
            // If a second row arrives during the rebound, ease out of the
            // current size instead of snapping back to the resting size.
            carry = Pulse(at - pulseAt);
            double interval = strength == 0 && hits > 2 ? gap / hits : gap;
            strength = Smooth((interval - 112) / 145);
            pulseAt = at;
        }
        last = at;
        if (gap == 0 && grade < latest.Grade) return;
        latest = (grade, name);
        if (at >= until || grade >= shown.Grade)
        {
            if (shown != latest || (gap > 300 && strength > 0)) changed = at;
            shown = latest;
            until = at + (rules.BreaksCombo(grade) ? 180 : grade switch
            {
                Grade.Perfect => 95, Grade.Great => 115, Grade.Good => 135, _ => 160
            });
        }
    }

    private float Pulse(double phase)
    {
        if (phase < 32) return carry + (strength - carry) * Smooth(phase / 32);
        return strength * (1 - Smooth((phase - 40) / 105));
    }

    public FeedbackPose Sample(double now)
    {
        double age = now - last;
        if (!double.IsFinite(age) || age < 0) return new(default, "", 0, 0, 0, 0, 1, 0);
        if (now >= until && shown != latest)
        {
            shown = latest;
            changed = until;
        }
        double phase = now - pulseAt;
        float settle = strength * Smooth((phase - 85) / 60) * (1 - Smooth((phase - 145) / 50));
        float rise = (1 - Smooth((now - changed) / 76)) * (.35f + .65f * strength);
        float fade = Smooth((age - (shown.Grade >= Grade.Ok ? 280 : 180)) / 160);
        return new(shown.Grade, shown.Text, Pulse(phase), settle, rise, 1 - fade,
            Smooth((now - broken) / 165), 1 - Smooth((now - restarted) / 55));
    }

    private static float Smooth(double value)
    {
        float t = (float)Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
