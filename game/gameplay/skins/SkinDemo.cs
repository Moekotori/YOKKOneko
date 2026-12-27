using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// One deterministic loop for both the skin browser and the HUD editor.
// Only the presentation adapters see these poses. No chart or audio is loaded.
internal static class SkinDemo
{
    internal const float Speed = .57f, Cycle = 1.6f, DefaultSpeed = .46f;
    private static readonly (float From, float To)[] presses = [(0, .33f), (.68f, .75f), (1.03f, 1.1f)];
    internal static System.ReadOnlySpan<(float From, float To)> Presses => presses;
    internal static float Phase(double seconds, int lane) => (float)((seconds * .57 + lane * .32) % 1.6);
    internal static float DefaultPhase(double seconds, int lane) =>
        (float)(((seconds - .36) * DefaultSpeed + lane * .29 + .18) % 1);

    public static int Draw(SkinField field, double seconds, float health, string[]? keys = null,
        BmsLayout bms = default)
    {
        int pressed = 0;
        field.BeginField(seconds);
        var deck = field.Deck;
        var mode = field.Mode;
        float height = field.Size.Y;
        if (mode.BarHeight > 0) field.BarLine((float)(1 - seconds % 1) * field.Travel);
        deck?.Line(field.StageLeft, field.StageRight - field.StageLeft, field.Travel);
        for (int i = 0; i < mode.Keys; i++)
        {
            float phase = Phase(seconds, i);
            bool down = Active(phase);
            if (down) pressed |= 1 << i;
            field.Textures.Signals?.DemoLane(i, down, phase < .33f);
            if (deck != null)
            {
                var pose = new StageKey(down, bms.IsScratch(i), SincePress(phase) * 1000, seconds * 1000);
                deck.Key(pose, i, field.LaneCenter(i), field.LaneWidth(i), field.Travel,
                    new Color(mode.Lanes[i].LightColor), field.GetThemeDefaultFont(),
                    keys != null && keys.Length > i ? keys[i] : "");
            }
            else
            {
                field.LaneLight(i, down);
                if (field.KeysBehind) field.Receptor(i, down);
            }
            float remaining = phase < .33f ? -phase : 1.6f - phase;
            field.DrawNote(i, Mathf.Max(remaining, 0) * height, i % 4, (remaining + .33f) * height, remaining <= 0);
            field.DrawNote(i, Mathf.PosMod(.68f - phase, 1.6f) * height, 0);
            field.DrawNote(i, Mathf.PosMod(1.03f - phase, 1.6f) * height, 1);
            if (deck == null && !field.KeysBehind) field.Receptor(i, down);
        }
        field.Textures.Signals?.Demo(seconds);
        field.FinishField(health);
        for (int i = 0; i < mode.Keys; i++)
        {
            float phase = Phase(seconds, i);
            if (Active(phase)) field.Effect(i, phase < .33f, SincePress(phase));
        }
        return pressed;
    }

    private static bool Active(float phase)
    {
        foreach (var (from, to) in presses)
            if (phase >= from && phase < to) return true;
        return false;
    }

    private static double SincePress(float phase)
    {
        for (int i = presses.Length - 1; i >= 0; i--)
            if (phase >= presses[i].From) return (phase - presses[i].From) / Speed;
        return 0;
    }
}
