using System;

namespace YokkoNeko.Gameplay;

// All distances are fractions of the judgement label height. Artwork and
// native text can share a pulse without sharing layout or font metrics.
internal readonly record struct BmsMotion(float Pulse, float Opacity, float Lift, float Palette)
{
    public float RatingScale => 1 + Pulse * .064f;
    public float ComboScale => 1 + Pulse * .038f;
    public static BmsMotion Still => new(0, 1, 0, 1);
}

internal sealed class BmsFeedback
{
    private double stamp = double.NegativeInfinity, started, clock;
    private float from, peak;

    public BmsMotion Sample(double now, double hit, double ageMs, bool warning, bool reset)
    {
        if (reset || now < clock || hit < stamp || !double.IsFinite(hit))
            stamp = double.NegativeInfinity;
        clock = now;
        if (!double.IsFinite(hit) || ageMs < 0) return default;
        if (hit != stamp)
        {
            // Sample at the event, not at the frame that first observes it.
            // Chords share one pulse. Dense streams settle into a much smaller one.
            double at = now - ageMs;
            double gap = double.IsFinite(stamp) ? Math.Max(0, at - started) : double.PositiveInfinity;
            from = Pulse(gap);
            peak = (.34f + .66f * Smooth((gap - 35) / 125)) * (warning ? .65f : 1);
            started = at;
            stamp = hit;
        }
        double age = now - started;
        float fade = Smooth((age - (warning ? 282 : 164)) / 158);
        float pulse = Pulse(age);
        // A continuous palette avoids resetting the atlas colour on every jack.
        float palette = (float)((now % 540 + 540) % 540 / 180);
        return new(pulse, 1 - fade, .046f * pulse + .07f * fade, palette);
    }

    private float Pulse(double age)
    {
        if (age >= 158) return 0;
        if (age < 32) return from + (peak - from) * Smooth(age / 32);
        return peak * (1 - Smooth((age - 32) / 126));
    }

    private static float Smooth(double progress)
    {
        float t = (float)Math.Clamp(progress, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
