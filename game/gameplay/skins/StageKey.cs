using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The preview supplies visual state only. It never needs a round or audio clock.
internal readonly record struct StageKey(bool Down, bool Scratch, double AgeMs, double TimeMs)
{
    public bool Upscroll { get; init; }

    // Cancel the cabinet reflection around the centre of the keycap for text.
    public void PrepareCaption(Godot.Control canvas, float centerY)
    {
        if (Upscroll) canvas.DrawSetTransform(new(0, canvas.Size.Y - 2 * centerY));
    }

    private bool Beatoraja { get; init; }
    private double ReleaseAge { get; init; }
    private double FlashAge { get; init; }
    private float Peak { get; init; }

    // The switch follows physical contact. A short beam after release keeps
    // even a sub-frame jack readable without holding the keycap down.
    public float Light(float legacyMs)
    {
        if (!Beatoraja) return Down ? 1 : Fade(AgeMs, legacyMs);
        float attack = Fade(AgeMs, 55);
        float power = .56f + .44f * attack * attack;
        float release = Down ? 1 : Fade(ReleaseAge, 76);
        return power * release * release;
    }

    public float Depth(float light) => Beatoraja ? (Down ? 1 : Fade(ReleaseAge, 35)) : light;

    public float Flash(float light)
    {
        if (!Beatoraja) return light;
        float fade = Fade(FlashAge - 14, 114);
        return Peak * fade * fade;
    }

    private static float Fade(double age, float length) => System.Math.Clamp(1 - (float)age / length, 0, 1);

    public static StageKey From(PlayFrame play, int lane)
    {
        ref readonly var state = ref play.Lane(lane);
        if (play.Rules.Family == JudgeFamily.Bms)
            return new(play.ReceptorLit(lane), play.Chart.Bms.IsScratch(lane), state.PressAgeMs, play.DisplayTimeMs)
            {
                Beatoraja = true, ReleaseAge = state.ReleaseAgeMs, FlashAge = state.FlashAgeMs,
                Peak = state.FlashGrade == Grade.Perfect ? 1 : .72f
            };
        return new(play.ReceptorLit(lane), play.Chart.Bms.IsScratch(lane),
            play.JudgementTimeMs - System.Math.Max(state.PressMs, state.HitMs), play.DisplayTimeMs);
    }
}
