using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Pages;

public partial class SkinPreview : SkinField
{
    private double seconds;
    private double demoRate = 1;
    private bool paused;
    private PreparedSkin? presentation;
    private SkinPreview? comparison;

    private LanePerspective perspective = null!;

    public override void _EnterTree() => GetViewport().SizeChanged += ResizeBuffer;

    private void ResizeBuffer() => perspective?.Resize();

    protected override void OnDirectionChanged() => Arrange();

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= ResizeBuffer;
        base._ExitTree();
    }

    public override void _Ready()
    {
        laneCanvas = new Control
        {
            Name = "Lanes", ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore, Size = Size
        };
        AddChild(laneCanvas);
        laneCanvas.Draw += DrawLanes;
        perspective = new(this, laneCanvas);
        Resized += Arrange;
    }

    public override void SetLayout(int top, int bottom, bool center, bool plain, int variant, int tilt = 0)
    {
        base.SetLayout(top, bottom, center, plain, variant, tilt);
        Arrange();
    }

    private void Arrange()
    {
        Surface.Size = Size;
        LayoutLanes(force: true);
        perspective.Arrange(Layout.Tilt, StageCenter, LaneY(Travel), Upscroll);
        RedrawField();
    }

    public int PreviewKeys() => Mode.Keys;
    public void ShowDefault(int keys) => Apply(new(SkinMode.Default(keys), new()), 0, default);

    internal override void Apply(PreparedSkin skin, float amount, SkinLayout layout, SkinTextures? reference = null)
    {
        base.Apply(skin, amount, layout, reference);
        // Keep only the description. The original decoded pixel arrays can be collected.
        presentation = skin with { Images = [] };
        Arrange();
    }

    public bool PinReference(SkinPreview target)
    {
        if (presentation == null || target == this) return false;
        DropReference();
        comparison = target;
        target.SetProcess(false);
        target.seconds = seconds;
        target.demoRate = demoRate;
        target.DirectionOverride = DirectionOverride;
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
        perspective.Clear();
        base.ClearSkin();
    }

    public void FocusStage(bool focus)
    {
        FocusLanes = focus;
        comparison?.FocusStage(focus);
        Arrange();
    }
    public void SetDemoSpeed(double speed) =>
        demoRate = new ManiaScroll(speed).PixelsPerMs(1) * 1000 / SkinDemo.Speed;

    public void PauseDemo(bool pause) => paused = pause;
    public override void _Process(double delta)
    {
        if (paused || !GetWindow().HasFocus()) return;
        seconds += delta * demoRate;
        if (comparison != null)
        {
            comparison.seconds += delta * comparison.demoRate;
            comparison.RedrawField();
        }
        RedrawField();
    }

    private void DrawLanes()
    {
        SkinDemo.Draw(this, seconds, bms: presentation?.DeckLayout ?? default);
        Burst(1, seconds % 5);
    }

    public override void _Draw()
    {
        if (Hud is { } hud)
        {
            DrawHudMeter(.62f, true);
            DrawCounters(hud, "0765432", "98.65%", "128", 12);
            if (SampleRating is { } rating && seconds % 1.2 < .44)
                DrawRating(rating, seconds % 1.2);
        }
    }
}
