using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Pages;

public partial class SkinPreview : SkinField
{
    private double seconds;
    private bool paused;
    private PreparedSkin? presentation;
    private SkinPreview? comparison;

    public void ShowDefault(int keys) => Apply(new(SkinMode.Default(keys), new()), 0, default);

    internal override void Apply(PreparedSkin skin, float amount, SkinLayout layout, SkinTextures? reference = null)
    {
        base.Apply(skin, amount, layout, reference);
        // Keep only the description. The original decoded pixel arrays can be collected.
        presentation = skin with { Images = [] };
    }

    public bool PinReference(SkinPreview target)
    {
        if (presentation == null || target == this) return false;
        DropReference();
        comparison = target;
        target.SetProcess(false);
        target.seconds = seconds;
        target.FocusStage(FocusLanes);
        target.Apply(presentation, Cut, Layout, Textures);
        return true;
    }

    public void DropReference()
    {
        comparison?.ClearSkin();
        comparison = null;
    }

    public override void ClearSkin()
    {
        DropReference();
        presentation = null;
        base.ClearSkin();
    }

    public void FocusStage(bool focus)
    {
        FocusLanes = focus;
        comparison?.FocusStage(focus);
        QueueRedraw();
    }
    public void PauseDemo(bool pause) => paused = pause;
    public override void _Process(double delta)
    {
        if (paused || !GetWindow().HasFocus()) return;
        seconds += delta;
        if (comparison != null)
        {
            comparison.seconds = seconds;
            comparison.QueueRedraw();
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        SkinDemo.Draw(this, seconds, .62f, bms: presentation?.DeckLayout ?? default);
        if (Hud is { } hud)
        {
            Burst(1, seconds % 5);
            DrawCounters(hud, "0765432", "98.65%", "128", 12);
            if (SampleRating is { } rating && seconds % 1.2 < .44)
                DrawRating(rating, seconds % 1.2);
        }
    }
}
