using System;
using System.Diagnostics;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class PlayField : SkinField
{
    [Signal] public delegate void PauseRequestedEventHandler(InputEvent press);

    private bool custom;
    private protected bool HasSkin => custom;
    private protected BmsHud? bmsHud;
    internal Rect2 BackgroundFrame => bmsHud is { Background: var area } && area.HasArea()
        ? new(Position + area.Position, area.Size) : default;
    internal Rect2 BgaFrame => bmsHud is { BgaFrame: var area } && area.HasArea()
        ? new(Position + area.Position, area.Size) : default;
    private int burstMilestone;
    private double burstTime;
    private readonly PlayCounters counters = new();
    private readonly ManiaFeedback maniaFeedback = new();
    private readonly BmsFeedback bmsFeedback = new();
    private BmsMotion bmsMotion;
    private readonly LaneCaptions laneCaptions = new();
    private PlayArea area = null!;
    private Control backdrop = null!, clip = null!;
    internal Rect2 PlayBounds => area.Bounds;
    private bool backdropRequested;
    internal void ShowLaneBackdrop(bool enabled)
    {
        backdropRequested = enabled;
        area.ShowBackdrop(enabled && !Mode.SolidLanes);
    }
    private HudLayout widgets = null!;
    private protected HudReadouts readouts = null!;
    protected bool ShowKeys { get; private set; }
    internal HudLayout Widgets => widgets;
    public bool HudUsesArtwork(string name) => name != "PlayArea" && widgets[name].Artwork;
    private PreparedSkin? appearance;
    private StageClearance? clearance;
    internal Guid ActiveSkinId => appearance?.Id ?? Guid.Empty;
    public string HudSkinId() => ActiveSkinId == Guid.Empty ? "" : ActiveSkinId.ToString();

    internal void ShareAppearance(PlayField target)
    {
        target.DirectionOverride = DirectionOverride;
        target.PrepareSkin(appearance, Cut, Layout, clearance, Textures);
    }

    protected override void OnDirectionChanged()
    {
        if (custom) LayoutLanes(force: true);
        if (area != null) ArrangeHud();
    }

    internal void PrepareSkin(PreparedSkin? skin, float cut, SkinLayout layout,
        StageClearance? measured, SkinTextures? source = null)
    {
        custom = skin != null;
        previousCount = -1;
        if (skin != null)
        {
            laneCaptions.Dispose();
            bmsHud?.Restore();
            widgets.Restore(Size);
            Apply(skin, cut, layout, source);
            area.ShowBackdrop(backdropRequested && !Mode.SolidLanes);
            clearance = measured;
            // A paused editor can share textures without retaining decoded image buffers.
            appearance = skin with { Images = [] };
            bmsHud = layout.Plain ? null : Deck switch
            {
                OrbitStage orbit => new OrbitHud(this, orbit),
                AerialStage aerial => new AerialHud(this, aerial),
                BmsStage generic => new GenericHud(this, generic),
                _ => null
            };
        }
        else
        {
            ClearSkin();
            SetLayout(layout.Top, layout.Bottom, layout.Center, layout.Plain, 0, layout.Tilt);
            SetCut(cut);
        }
        ArrangeHud();
    }

    public override void ClearSkin()
    {
        laneCaptions.Dispose();
        readouts?.Dispose();
        widgets?.ReleasePictures();
        bmsHud?.Restore();
        bmsHud = null;
        appearance = null;
        clearance = null;
        custom = false;
        area?.ClearPerspective();
        area?.ShowBackdrop(false);
        base.ClearSkin();
    }

    public override void _EnterTree() => GetViewport().SizeChanged += ResizeLanes;

    private void ResizeLanes()
    {
        laneCaptions.Invalidate();
        area?.ResizeBuffer();
    }

    public override void _Ready()
    {
        clip = GetNode<Control>("PlayArea");
        area = new(clip);
        laneCanvas = area.Surface;
        laneCanvas.Draw += DrawLanes;
        backdrop = GetNode<Control>("DeckBackdrop");
        backdrop.Draw += DrawBackdrop;
        Elements = widgets = new(this);
        readouts = new(widgets);
        Resized += ArrangeHud;
        ArrangeHud();
    }

    public override void ConfigureLanes(float widthPercent, float shift)
    {
        base.ConfigureLanes(widthPercent, shift);
        if (area != null) ArrangeHud();
    }

    private void DrawBackdrop()
    {
        if (showHud) bmsHud?.DrawBackdrop(backdrop, PlayBounds.Position.X, PlayBounds.End.X);
    }

    internal void DrawBgaTrim(Control picture) => bmsHud?.DrawBgaTrim(picture);

    internal virtual void PrepareCopy(Control control)
    {
        if (control is KeyStrip strip) strip.Bind(captions);
    }

    private HudTrack metadata;
    private string localPlayer = "";

    public void SetHudPlayer(string name) => localPlayer = name;

    public void SetHudMetadata(Godot.Collections.Dictionary data)
    {
        string Read(string key, string fallback = "") => data.TryGetValue(key, out var value) ? value.AsString() : fallback;
        string player = Read("player");
        bool sample = this is HudSample;
        if (player.Length == 0)
            player = sample ? "Haru" : localPlayer.Length > 0 ? localPlayer : Tr("profile.player");
        metadata = new("", Read("artist", "YOKKO"), Read("creator", "YOKKO"), "", player,
            Read("source", sample ? "Blue Signal" : ""), Read("ranked_status", sample ? "Ranked" : "Unknown"),
            data.TryGetValue("cs", out var size) ? size.AsDouble() : 0,
            data.TryGetValue("ar", out var ar) ? ar.AsDouble() : sample ? 8 : -1);
    }

    public virtual void SetHudLayout(Godot.Collections.Dictionary settings, string title = "", string version = "")
    {
        area.Read(settings);
        widgets.Read(settings, Size);
        readouts.Track(metadata with { Title = title, Version = version });
        ArrangeHud();
        previousCount = -1;
    }

    public Rect2 HudInsetBounds() => bmsHud != null && bmsHud.ReadoutBounds.HasArea() ? bmsHud.Background : default;

    public Rect2 HudBounds(string name) => name == "PlayArea" ? PlayBounds : widgets[name].Bounds;
    public Rect2 ReplayDeckBounds() => bmsHud == null ? default : PlayBounds;
    public bool HudDefaultVisible(string name) => name == "PlayArea" || widgets[name].DefaultVisible;

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= ResizeLanes;
        if (laneCanvas != null) laneCanvas.Draw -= DrawLanes;
        if (backdrop != null) backdrop.Draw -= DrawBackdrop;
        laneCaptions.Dispose();
        widgets?.ReleasePlates();
        readouts?.Dispose();
        base._ExitTree();
    }

    private void ArrangeHud()
    {
        if (Size.X <= 0 || Size.Y <= 0) return;
        Surface.Size = Size;
        widgets.Restore(Size);
        if (custom) LayoutLanes();
        float travel = custom ? Travel : DefaultStage.Line(Size.Y, HitShift);
        area.Arrange(Size, custom ? StageLeft : Left, custom ? StageRight - StageLeft : Width * LaneCount,
            travel, Upscroll, Layout.Tilt, custom || fall != null);
        float center = custom ? StageCenter : Size.X / 2;
        bool skinLayout = custom && !Layout.Plain;
        // A note-only theme has one shared feedback anchor. Authored HUDs
        // can position the judgement and combo independently, even in reverse.
        bool stack = !skinLayout || (Hud == null && Deck == null && Mode.Ratings == null
            && Mathf.IsEqualApprox(ComboY, RatingY));
        float ratingY = skinLayout ? RatingY : Size.Y * (Upscroll ? 2f / 3 : 1f / 3);
        widgets.PlaceFeedback(new(skinLayout ? ComboX : center, skinLayout ? ComboY : ratingY),
            new(center, ratingY), stack);
        Countdown.Arrange(PlayBounds, Upscroll);
        if (custom && !Layout.Plain)
        {
            ArrangeArtwork(widgets, ScoreMargin, SampleRating, PlayBounds);
            bmsHud?.Arrange(PlayBounds.Position.X, PlayBounds.End.X, area.Map(new(0, travel)).Y);
        }
        bool mania = Textures.Mania != null && !Layout.Plain;
        widgets.Arrange(Size, area, bmsHud != null, mania);
        if (mania && clearance != null)
            RivalPlacement.Arrange(this, area, clearance);
        counters.Arrange(widgets, custom);
        HitErrorLayout.Arrange(readouts.HitError, this, area, travel, clearance, bmsHud);
        backdrop.QueueRedraw();
        RedrawField();
    }

    private readonly Key[][] bindings = new Key[PlayChart.MaxLanes + 1][];
    private readonly AlternateKey[] alternates = new AlternateKey[PlayChart.MaxLanes + 1];
    private readonly LaneBindings[] laneBindings = new LaneBindings[PlayChart.MaxLanes + 1];
    internal AlternateKey Alternate(int count) => alternates[count];
    public void BindKeys(int[] row, int centerAlternate) => BindLayout(row, centerAlternate, []);
    public void BindLayout(int[] row, int centerAlternate, int[] additional)
    {
        bindings[row.Length] = Array.ConvertAll(row, key => (Key)key);
        alternates[row.Length] = new(row.Length / 2, centerAlternate);
        laneBindings[row.Length] = new(row, alternates[row.Length], additional);
    }
    public int ScratchAxis { get; set; } = -1;
    private readonly ScratchControls scratch = new();
    private Sprite? SkinRating(PlayFrame judge)
    {
        if (!widgets.Rating.AnyArtwork || Mode.Ratings is not { Length: 6 } ratings) return null;
        // Malody's BEST / COOL / GOOD / MISS use the same four artwork slots as YOKKO.
        bool fourGrades = judge.Rules.Family is JudgeFamily.Neko or JudgeFamily.Malody;
        if (Mode.Stage != null)
        {
            if (judge.Rules.Family == JudgeFamily.Quaver) return ratings[(int)judge.LastGrade];
            if (!fourGrades) return null;
            return judge.LastGrade switch
            {
                Grade.Perfect => ratings[1] ?? ratings[0], Grade.Great => ratings[2],
                Grade.Good => ratings[3], _ => ratings[5]
            };
        }
        if (judge.Rules.Family == JudgeFamily.Osu) return ratings[(int)judge.LastGrade];
        if (!fourGrades) return null;
        return judge.LastGrade switch
        {
            Grade.Perfect => ratings[0] ?? ratings[1], Grade.Great => ratings[1] ?? ratings[2],
            Grade.Good => ratings[3] ?? ratings[4], _ => ratings[5]
        };
    }
    private static readonly Color KeyInk = DefaultStage.Ink;
    private readonly LaneContacts contacts = new();
    internal int[] PhysicalKeys(int count) => Array.ConvertAll(bindings[count], k => (int)k);
    public int RawLaneMask() => bridge?.RawMask ?? 0;
    public bool RawInputActive() => RawLaneMask() != 0;
    public bool LanePressed(int lane) =>
        (uint)lane < keys.Length && bridge?.Live is { } play && play.Lane(lane).Down;
    public string KeyboardStatus() => bridge?.RawInputEnabled == false ? "disabled" : bridge?.Keyboard?.Status ?? "not-bound";
    private PlayBridge bridge = null!;
    private Key[] keys = [];
    private Font font = null!;
    private string[] captions = [];
    private int previousCount, previousCombo;
    private TimingReadout timing = null!;
    protected virtual int LaneCount => keys.Length == 0 ? 4 : keys.Length;
    private float Width => DefaultStage.Column(LaneCount, Size.X, WidthScale);
    private float Left => (Size.X - Width * LaneCount) / 2;
    [Export] public Label Score { get; set; } = null!;
    [Export] public Label Accuracy { get; set; } = null!;
    [Export] public ScoreDifference? Difference { get; set; }
    [Export] public Label Combo { get; set; } = null!;
    [Export] public Label Rating { get; set; } = null!;
    [Export] public ResumeCountdown Countdown { get; set; } = null!;
    private readonly ScrollSpeedBridge scroll = new();
    public ScrollSpeedBridge ScrollSettings() => scroll;

    private bool showHud = true;
    public void ShowHud(bool enabled)
    {
        showHud = enabled;
        backdrop.QueueRedraw();
        RedrawField();
        if (!enabled) widgets.Difference.Show(false);
        previousCount = -1;
        if (timing != null) timing.Visible = enabled && bridge?.ShowTiming == true;
    }

    public void Activate(PlayBridge source, bool frozen = false)
    {
        EndFall();
        laneCaptions.Dispose();
        bridge = source;
        font = GetThemeDefaultFont();
        var play = source.Live!;
        clip.Visible = backdrop.Visible = !play.Mods.IsCinema;
        GetNode<Control>("StoryOverlay").Visible = !play.Mods.IsCinema;
        if (play.Mods.IsCinema)
            foreach (var child in GetChildren())
                if (child is Control control) control.Hide();
        widgets.Difference.Show(false);
        timing = GetNode<TimingReadout>("Timing");
        timing.Reset(source.OutputFallback);
        keys = bindings[play.Chart.Keys];
        ArrangeHud();
        if (!frozen && showHud && !play.Mods.IsCinema) CounterGlyphs.Prepare(widgets, play.Rules);
        ResetContacts();
        captions = Array.ConvertAll(keys, k => PointerKeys.Caption((int)k) is { Length: > 0 } mouse ? mouse : (int)k is >= 33 and <= 126
            ? ((char)k).ToString() : OS.GetKeycodeString(k).ToUpperInvariant());
        previousCount = -1;
        widgets.BindKeys(captions);
        burstMilestone = play.Result.Combo / 100;
        burstTime = double.NegativeInfinity;
        Countdown.Present(play);
        Show();
        SetProcess(!frozen);
        if (frozen) _Process(0);
        RedrawField();
    }

    private FailureFall? fall;
    public bool HasFall() => fall != null;

    internal void FreezeFailure(PlayFrame final)
    {
        _Process(0); // Include the last miss and the empty gauge before detaching input.
        fall = new(final);
        // Falling notes may travel beyond both outer gutters.
        if (!custom && Layout.Tilt > 0) ArrangeHud();
    }

    public void ShowFall(float progress)
    {
        if (fall == null) return;
        Show();
        fall.Present(this, progress);
        RedrawField();
    }

    public void EndFall()
    {
        if (fall == null) return;
        fall = null;
        Hide();
        PivotOffset = Vector2.Zero;
        Scale = Vector2.One;
        Rotation = 0;
        Modulate = Colors.White;
    }

    public void ResetContacts()
    {
        contacts.Reset();
        laneBindings[keys.Length]?.Reset();
        if (bridge?.Live is { } play) scratch.Reset(play.Chart.Bms, ScratchAxis, bridge, contacts);
    }

    internal void DeviceEdge(long at, int lane, bool down)
    {
        if (!IsVisibleInTree() || bridge?.Live is not { HasRecordedInput: false } play ||
            (uint)lane >= play.Chart.Keys) return;
        if (play.Chart.Bms.Manual) scratch.Update(at);
        if (contacts.Changed(lane, down)) bridge.InputAt(at, lane, down);
    }

    // Both sides are usable after moving the score. A lane always owns its touches.
    private bool OnScore(Vector2 point, bool touch)
    {
        if (area.TryLaneX(point, out _)) return false;
        if (showHud && !bridge.Cinema())
        {
            bool usable = false;
            foreach (var item in widgets.Score.Placements)
            {
                if (!item.Enabled) continue;
                var bounds = item.Bounds;
                if (bounds.HasPoint(point)) return true;
                // Extra scores can pause too, without removing the fallback
                // corner when the primary target lies underneath the lanes.
                if (item != widgets.Score) continue;
                var overlap = PlayBounds.Intersection(bounds);
                usable = bounds.Size.X - overlap.Size.X >= 48 || bounds.Size.Y - overlap.Size.Y >= 48;
            }
            if (usable) return false;
        }
        // Keep touch-only devices usable even when the score is hidden or behind the lanes.
        float corner = Size.X - PlayBounds.End.X < 80 && PlayBounds.Position.X >= 80 ? 0 : Size.X - 140;
        return touch && new Rect2(corner, 0, 140, 120).HasPoint(point);
    }

    protected const float ScoreMargin = 30;

    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey or InputEventScreenTouch or InputEventMouseButton or InputEventJoypadMotion)) return;
        long at = Stopwatch.GetTimestamp();
        if (!IsVisibleInTree() || bridge?.Live == null) return;
        if (!bridge.Live.HasRecordedInput && laneBindings[keys.Length] is { } inputs &&
            inputs.Handle(e, bridge.RawMask, out int bound, out bool pressed, out bool edge, out bool pulse))
        {
            GetViewport().SetInputAsHandled();
            if (bridge.Live.Chart.Bms.Manual) scratch.Update(at);
            if (edge && contacts.Changed(bound, pressed)) bridge.InputAt(at, bound, pressed);
            if (edge && pulse && contacts.Changed(bound, false)) bridge.InputAt(at, bound, false);
            return;
        }
        Vector2? press = e switch
        {
            InputEventScreenTouch { Pressed: true, Canceled: false } tap => tap.Position,
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click => click.Position,
            _ => null
        };
        Vector2 point = default;
        if (press is { } screenPoint) point = GetGlobalTransformWithCanvas().AffineInverse() * screenPoint;
        if (press.HasValue && OnScore(point, e is InputEventScreenTouch))
        {
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.PauseRequested, e);
            return;
        }
        if (bridge.Live.HasRecordedInput) return;
        if (bridge.Live.Chart.Bms.Manual) scratch.Update(at);
        int lane;
        bool down, changed;
        if (e is InputEventScreenTouch touch)
        {
            int target = -1;
            if (touch.Pressed && !touch.Canceled)
            {
                if (!area.TryLaneX(point, out float x)) return;
                target = custom ? LaneAt(x) : Mathf.FloorToInt((x - Left) / Width);
                if ((uint)target >= keys.Length) return;
            }
            changed = contacts.Touch(touch, target, out lane, out down);
            if (lane < 0) return;
        }
        else
        {
            if (scratch.Input(e, at)) GetViewport().SetInputAsHandled();
            return;
        }
        GetViewport().SetInputAsHandled();
        if (changed) bridge.InputAt(at, lane, down);
    }

    internal void ReleaseIdleScratch(long now) => scratch.Update(now);
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || bridge?.Live is not { } play) return;
        if (play.Mods.IsCinema) return;
        if (showHud && widgets.Difference.AnyEnabled)
            foreach (var item in widgets.Difference.Placements)
                if (item.Enabled) ((ScoreDifference)item.Node).Present(play, bridge.Rival);
        if (showHud && bridge.ShowTiming) timing.Present(play.Timing, play.HasRecordedInput, RawInputActive());
        var result = play.Result;
        int count = result.Count + result.HoldDrops + result.EmptyPresses;
        bool changed = previousCount != count || previousCombo != result.Combo;
        bool reset = previousCount < 0 || count < previousCount;
        bool deck = bmsHud != null || play.Rules.Family == JudgeFamily.Bms;
        if (changed)
        {
            int milestone = result.Combo / 100;
            if (milestone > burstMilestone) burstTime = count == previousCount ? play.JudgementTimeMs : play.LastHitMs;
            burstMilestone = milestone;
            if (reset) UpdateHudVisibility(showHud, play.ShowHealth);
            if (showHud)
            {
                if (Textures.Mania != null || play.Rules.Family == JudgeFamily.Osu)
                    maniaFeedback.Update(play, reset, previousCombo, counters.Combo, previousCount != count);
                counters.Present(widgets, play, reset, deck, previousCount != count);
            }
            previousCount = count;
            previousCombo = result.Combo;
        }
        if (showHud) readouts.Present(play, changed, reset);
        double age = play.JudgementTimeMs - play.LastHitMs;
        if (deck)
        {
            bmsMotion = bmsFeedback.Sample(play.Keys.NowMs, play.LastHitMs, age / play.Rate,
                play.LastGrade >= Grade.Ok, reset);
            bool artwork = bmsHud?.HasRating(play) == true;
            if (widgets.Rating.Show(showHud && bmsMotion.Opacity > 0, artwork))
                foreach (var item in widgets.Rating.Placements)
                    if (item.Enabled && !(artwork && item.Artwork))
                        item.PulseLabel(bmsMotion.RatingScale, bmsMotion.Lift, bmsMotion.Opacity);
            if (showHud)
                foreach (var item in widgets.Combo.Placements)
                    if (item.Native) item.PulseLabel(bmsMotion.ComboScale, 0, 1);
        }
        else if (showHud)
        {
            float tickZoom = play.Rules.Family == JudgeFamily.Osu ? maniaFeedback.TickZoom(play) : 1;
            counters.Animate(widgets, play.Keys.NowMs, SkinRating(play) != null, reset, tickZoom);
        }
        else widgets.Rating.Show(false);
        Countdown.Present(play);
        RedrawField();
    }

    protected void UpdateHudVisibility(bool visible, bool showHealth)
    {
        widgets.Score.Show(visible);
        widgets.Accuracy.Show(visible);
        widgets.Combo.Show(visible);
        ShowKeys = widgets.Keys.Show(visible);
        readouts.Show(visible, showHealth);
    }

    private protected void DrawGauges(float health, float progress, bool showHealth)
    {
        if (bmsHud != null) bmsHud.Gauges(health, progress, showHealth);
        if (widgets.Progress.AnyEnabled)
            widgets.ProgressClock.Draw(this, widgets.Progress, progress, counters.Accuracy.Length, bmsHud != null);
    }

    public override void _Draw()
    {
        if (!showHud || (fall?.Frame ?? bridge?.Live) is not { } play || play.Mods.IsCinema) return;
        bool ratingVisible = bmsHud != null || play.Rules.Family == JudgeFamily.Bms
            ? bmsMotion.Opacity > 0 : SkinRating(play) != null
                ? play.JudgementTimeMs - play.LastHitMs < 440 : counters.RatingVisible;
        widgets.DrawStyles(play.ShowHealth, play.Result.Combo > 0, ratingVisible);
        double now = play.DisplayTimeMs, feedback = play.JudgementTimeMs;
        if (custom)
        {
            DrawHudMeter((float)play.Health, play.ShowHealth);
            bmsHud?.Readouts(play);
        }
        DrawGauges((float)play.Health, (float)Math.Clamp(now / Math.Max(1, play.Chart.EndMs), 0, 1), play.ShowHealth);
        if (!custom) return;
        double elapsed = feedback - play.LastHitMs;
        if (elapsed is >= 0 and < 440 && SkinRating(play) is { } rating)
            DrawRating(rating, elapsed / 1000, play.LastGrade == Grade.Miss);
        bmsHud?.Result(counters.Combo, play.LastName, play.LastGrade, bmsMotion, bmsHud.HasRating(play));
        if (Hud is not { } hud) return;
        if (Textures.Mania == null) DrawCounters(hud, counters.Score, counters.Accuracy, counters.Combo, ScoreMargin);
        else
        {
            var combo = maniaFeedback.Combo(play, hud, counters.Combo);
            DrawCounters(hud, counters.Score, counters.Accuracy, combo.Text, ScoreMargin, combo.Tint, combo.Zoom);
        }
    }

    protected virtual void DrawLanes()
    {
        if (bridge == null || (fall?.Frame ?? bridge.Live) is not { } play) return;
        if (play.Mods.IsCinema) return;
        var size = Size;
        double now = play.ScrollTimeAt(Stopwatch.GetTimestamp());
        // Visual calibration shifts the scrolling chart. Feedback starts on
        // the first frame containing the press or result, at either offset sign.
        double feedback = play.JudgementTimeMs;
        // Scale distance from the judgement line, never the audio or input timeline.
        float travel = custom ? Travel : DefaultStage.Line(size.Y, HitShift);
        double speed = scroll.Current.PixelsPerMs(size.Y, play.Rate);
        var view = play.Scroll;
        float padding = custom ? 128 : 20;
        view.BeginFrame(now, speed, travel - size.Y - padding, travel + padding);
        var mask = ManiaVisibilityPolicyResolver.Resolve(play.Mods, play.Result.Combo);
        bridge.LatchReceptors();
        if (showHud && ShowKeys)
            foreach (var item in widgets.Keys.Placements)
                if (item.Enabled) ((KeyStrip)item.Node).Present(play);
        if (custom)
        {
            BeginField(Math.Max(0, now) / 1000, play.Chart.Timing.EffectBeat(now), area.LaneOpacity);
            Textures.Signals?.Round(play, now, Textures.Beats);
            if (Mode.BarHeight > 0 && (Mode.BarColor & 255) != 0)
                foreach (float distance in view.VisibleBars()) BarLine(distance);
            DrawDeckLine();
            for (int i = 0; i < keys.Length; i++)
            {
                ref readonly var lane = ref play.Lane(i);
                bool down = play.ReceptorLit(i);
                if (Deck != null)
                    DrawDeckKey(StageKey.From(play, i), i, font, captions[i]);
                else
                {
                    LaneLight(i, down);
                    if (KeysBehind) Receptor(i, down);
                }
                var notes = play.Chart.Lane(i);
                foreach (int n in play.VisibleNotes(i))
                {
                    if (lane.Visibility.Hidden(n)) continue;
                    ref readonly var note = ref notes[n];
                    var path = play.ProjectNote(i, n, out bool active, out var brokenAt);
                    var drop = fall?.Drop(i, n, size.Y, Upscroll, ref path) ?? default;
                    DrawNote(i, path, note.BeatColor, note.IsHold, active, note.Kind,
                        drop.Shift, note.IsHold ? 0 : drop.Angle, ManiaFeedback.HoldTint(feedback, brokenAt));
                }
                if (Deck == null && !KeysBehind) Receptor(i, down);
                if (play.Presses != null && bridge.ShowPresses)
                    ReplayInk.Draw(Surface, play, i, LaneCenter(i), LaneWidth(i), ReceptorLine(i), Upscroll, speed, now);
                if (play.Offsets != null && bridge.ShowReplayOffsets)
                    ReplayOffsetInk.Draw(Surface, play, i, LaneCenter(i), LaneWidth(i), ReceptorLine(i),
                        Upscroll, speed, now, bridge.ReplayPaused ? font : null);
            }
            DrawMask(mask, StageLeft, StageRight - StageLeft, travel, Upscroll);
            FinishField(showHud);
            if (showHud && widgets.Combo.AnyEnabled) Burst(burstMilestone, (feedback - burstTime) / 1000);
            if (play.CountdownMs > 0) DrawWarning();
            for (int i = 0; i < keys.Length; i++)
            {
                ref readonly var lane = ref play.Lane(i);
                bool bms = Deck != null && play.Rules.Family == JudgeFamily.Bms;
                double age = (bms ? lane.FlashAgeMs : feedback - lane.HitMs) / 1000;
                if (age >= 0 && age < (Mode.Lanes[i].Flash?.EffectDuration ?? .155))
                    Effect(i, false, age, judgement: ActorEvent.W1 + (int)(bms ? lane.FlashGrade : lane.HitGrade));
                if (Textures.Mania != null && play.Rules.Family == JudgeFamily.Osu && !lane.Roll)
                {
                    var glow = lane.HoldGlow;
                    if (glow.Opacity > 0 && (play.CountdownMs <= 0 || lane.Sustaining))
                        Effect(i, true, glow.AgeMs / 1000, opacity: glow.Opacity);
                }
                else if (lane.Sustaining)
                {
                    double sustainAge = bms ? lane.HitAgeMs / 1000 : age;
                    Effect(i, true, double.IsFinite(sustainAge) ? sustainAge : 0, lane.Roll);
                }
                if (play.CountdownMs > 0 && (play.RegripMask & (1 << i)) != 0)
                    ResumeCountdown.MarkLane(Surface, LaneCenter(i), ReceptorLine(i), LaneWidth(i), Upscroll, play.Lane(i).Down);
            }
            return;
        }
        float w = Width, x0 = (size.X - w * keys.Length) / 2, line = LaneY(travel);
        DefaultStage.Background(Surface, x0, keys.Length * w, size.Y, play.Chart.Bms.Double);
        if (play.Chart.Timing.HasExplicitBars)
            foreach (float distance in view.VisibleBars())
                Surface.DrawRect(new(x0, line - Direction * distance - 1, keys.Length * w, 2), new Color(0xb9d9ff42u));
        for (int i = 0; i < keys.Length; i++)
        {
            float x = x0 + i * w;
            bool disc = play.Chart.Bms.IsScratch(i);
            int mirror = ScratchTrack.Stripe(play.Chart.Bms, i, keys.Length);
            Color accent = DefaultStage.Accent(mirror, disc, play.Chart.Bms.Manual || play.Chart.Bms.Double);
            ref readonly var lane = ref play.Lane(i);
            bool down = play.ReceptorLit(i);
            MirrorArtwork(true);
            DefaultStage.Receptor(Surface, x, w, travel, accent, down, lane.ReleaseAgeMs);
            DefaultStage.Hit(Surface, x, w, travel, accent, lane.HitAgeMs, lane.HitEdge != TimingEdge.Press);
            if (disc) ScratchTrack.Draw(Surface, x, travel, w, feedback - Math.Max(lane.PressMs, lane.HitMs), down);
            MirrorArtwork(false);
            var notes = play.Chart.Lane(i);
            foreach (int n in play.VisibleNotes(i))
            {
                if (lane.Visibility.Hidden(n)) continue;
                ref readonly var note = ref notes[n];
                var path = play.ProjectNote(i, n, out bool holding, out var brokenAt);
                var drop = fall?.Drop(i, n, size.Y, Upscroll, ref path) ?? default;
                float left = x + drop.Shift;
                float head = line - Direction * path.Head;
                if (note.IsHold)
                {
                    var span = SkinGeometry.Hold(path, w, Cut);
                    var tint = ManiaFeedback.HoldTint(feedback, brokenAt);
                    float a = line - Direction * span.Max, b = line - Direction * span.Min;
                    float top = Math.Max(0, Math.Min(a, b)), bottom = Math.Min(size.Y, Math.Max(a, b));
                    if (bottom > top)
                    {
                        // A reversing hold crosses its own lit key, which uses the lane colour.
                        var body = holding && span.Min < 0 ? accent.Lightened(.50f) : accent;
                        Surface.DrawRect(new(left + 12, top, w - 24, bottom - top), new Color(body * tint, holding ? 0.9f : 0.51f));
                    }
                    float end = line - Direction * span.Tail;
                    if (end >= -6 && end <= size.Y + 6) Surface.DrawRect(new(left + 7, end - 6, w - 14, 12), accent * tint);
                }
                if (head < -14 || head > size.Y + 14) continue;
                bool rotate = !note.IsHold && drop.Angle != 0;
                if (rotate)
                {
                    Surface.DrawSetTransform(new(left + w / 2, head), Mathf.DegToRad(drop.Angle));
                    left = -w / 2;
                    head = 0;
                }
                if (note.Kind != NoteKind.Mine)
                {
                    Surface.DrawRect(new(left + 5, head - 14, w - 10, 28), holding ? Colors.White : accent);
                    Surface.DrawRect(new(left + 5, head - 14, w - 10, 6), new Color(Colors.White, 0.78f));
                }
                if (note.Kind != NoteKind.Normal) DrawMarker(note.Kind, left + w / 2, head, w);
                if (rotate) Surface.DrawSetTransform(Vector2.Zero);
            }
            if (play.Presses != null && bridge.ShowPresses)
                ReplayInk.Draw(Surface, play, i, x + w / 2, w, line, Upscroll, speed, now);
            if (play.Offsets != null && bridge.ShowReplayOffsets)
                ReplayOffsetInk.Draw(Surface, play, i, x + w / 2, w, line, Upscroll, speed, now, bridge.ReplayPaused ? font : null);
        }
        laneCaptions.Draw(Surface, font, captions, play, KeyInk, x0, w, line + (Upscroll ? -47 : 71),
            mask.Mode != ManiaVisibilityMode.None || Layout.Top != 0 || Layout.Bottom != 0);
        DrawMask(mask, x0, keys.Length * w, travel, Upscroll);
        DrawCovers(x0, keys.Length * w);
        if (play.CountdownMs > 0 && play.RegripMask != 0)
            for (int i = 0; i < keys.Length; i++)
                if ((play.RegripMask & (1 << i)) != 0)
                    ResumeCountdown.MarkLane(Surface, x0 + (i + .5f) * w, line, w, Upscroll, play.Lane(i).Down);
    }

    private void DrawMask(ManiaVisibilityPolicy mask, float x, float width, float height, bool upsideDown)
    {
        if (mask.Mode == ManiaVisibilityMode.None) return;
        bool reverse = mask.CoverDirection == ManiaCoverDirection.AgainstScroll;
        void Band(float offset, float size, float alpha)
        {
            float y = reverse ? height - offset - size : offset;
            if (upsideDown) y = Size.Y - y - size;
            Surface.DrawRect(new(x, y, width, size), new Color(.03f, .07f, .14f, alpha));
        }
        void Fade(float cover, float length)
        {
            Band(0, cover, 1);
            float step = length / 24;
            for (int i = 0; i < 24; i++) Band(cover + step * i, step + .25f, 1 - (i + 1) / 24f);
        }
        if (mask.Mode == ManiaVisibilityMode.Flashlight)
        {
            // The original full-width window is centred and fades on both sides.
            float fade = height * 36 / 768;
            float edge = (height - (float)mask.FlashlightSize * height / 768) / 2 - fade;
            Fade(edge, fade);
            reverse = true;
            Fade(edge, fade);
            return;
        }
        float cover = height * (float)mask.Coverage;
        if (mask.Mode == ManiaVisibilityMode.Cover) Band(0, cover, 1);
        else Fade(cover, height * .14f);
    }
}
