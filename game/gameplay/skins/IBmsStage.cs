using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// BMS skins decorate the same note projection, input lanes and feedback clock.
internal interface IBmsStage
{
    void Frame(float left, float width);
    void Line(float left, float width, float hit);
    float KeyBottom(float hit);
    void Key(StageKey key, int i, float center, float width, float hit, Color accent, Font font, string caption);
}

// The preview supplies visual state only. It never needs a round or audio clock.
internal readonly record struct StageKey(bool Down, bool Scratch, double AgeMs, double TimeMs)
{
    public static StageKey From(PlayFrame play, int lane)
    {
        ref readonly var state = ref play.Lane(lane);
        return new(play.ReceptorLit(lane), play.Chart.Bms.IsScratch(lane),
            play.JudgementTimeMs - System.Math.Max(state.PressMs, state.HitMs), play.DisplayTimeMs);
    }
}
