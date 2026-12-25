using Godot;
using YokkoNeko.Gameplay;

namespace YokkoNeko.Pages;

public partial class SkinPreview : SkinField
{
    private double seconds;
    private bool paused;
    public void FocusStage(bool focus)
    {
        FocusLanes = focus;
        QueueRedraw();
    }
    public void PauseDemo(bool pause) => paused = pause;
    public override void _Process(double delta)
    {
        if (paused || !GetWindow().HasFocus()) return;
        seconds += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        BeginField(seconds);
        if (Mode.BarHeight > 0) BarLine((float)(1 - seconds % 1) * Travel);
        for (int i = 0; i < Mode.Keys; i++)
        {
            float phase = (float)((seconds * .57 + i * .32) % 1.6);
            bool down = phase < .33f || phase is >= .68f and < .75f || phase is >= 1.03f and < 1.1f;
            LaneLight(i, down);
            if (KeysBehind) Receptor(i, down);
            float remaining = phase < .33f ? -phase : 1.6f - phase;
            DrawNote(i, Mathf.Max(remaining, 0) * Size.Y, i % 4, (remaining + .33f) * Size.Y, remaining <= 0);
            DrawNote(i, Mathf.PosMod(.68f - phase, 1.6f) * Size.Y, 0);
            DrawNote(i, Mathf.PosMod(1.03f - phase, 1.6f) * Size.Y, 1);
            if (!KeysBehind) Receptor(i, down);
        }
        FinishField(.62f);
        for (int i = 0; i < Mode.Keys; i++)
        {
            float phase = (float)((seconds * .57 + i * .32) % 1.6);
            if (phase < .33f || phase is >= .68f and < .75f || phase is >= 1.03f and < 1.1f)
                Effect(i, phase < .33f, (phase < .33f ? phase : phase < .75f ? phase - .68f : phase - 1.03f) / .57);
        }
        if (Hud is { } hud)
        {
            Burst(1, seconds % 5);
            DrawDigits(hud.Score, "0765432", Size.X - 12, Size.Y * .055f, 1, true);
            DrawDigits(hud.Score, "98.65%", Size.X - 12, Size.Y * .115f, .64f, true);
            DrawDigits(hud.Combo, "128", StageCenter, ComboY, hud.OverlayScale);
            if (Mode.Ratings is { Length: >= 2 } ratings && (ratings[0] ?? ratings[1]) is { } rating && seconds % 1.2 < .44)
                DrawRating(rating, seconds % 1.2);
        }
    }
}
