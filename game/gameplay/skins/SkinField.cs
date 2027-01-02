using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// All coordinates come from presentation data. No input handling or judgement here.
public partial class SkinField : Control
{
    // Keep lane art and HUD on separate canvases in both preview and play.
    private protected Control? laneCanvas;
    protected Control Surface => laneCanvas ?? this;
    internal void RedrawField()
    {
        laneCanvas?.QueueRedraw();
        QueueRedraw();
    }

    private SkinMeter hudMeter;
    internal Rect2 HealthBounds(HudWidget item) => Hud is { } hud && item.Artwork
        ? hudMeter.Bounds(textures, hud, Size.Y, item) : item.Bounds;
    private readonly SkinTextures textures = new();
    private ReceptorField? receptors;
    internal SkinTextures Textures => textures;
    private protected HudLayout? Elements { get; set; }
    internal IBmsStage? Deck { get; private set; }
    protected SkinLayout Layout { get; private set; }
    protected bool FocusLanes { get; set; }
    protected SkinHud? Hud => Layout.Plain ? null : Mode.Hud;
    protected float StageCenter => origin + total / 2;
    internal float StageLeft => origin;
    internal float StageRight => origin + total;
    internal float SideWidth(Sprite wall) => Layout.Plain ? 0 :
        receptors != null ? laneArea.Y / textures.Aspect(wall) : textures.LegacyWidth(wall) * scale;
    protected float ComboY => PositionY(Hud?.ComboPosition ?? 160);
    protected float ComboX => StageCenter + (Hud?.Counters?.ComboX ?? 0) * scale;
    protected float RatingY => PositionY(Mode.ScorePosition);
    private float PositionY(float y) => Size.Y * (Upscroll ? 480 - y : y) / 480;
    internal bool KeysBehind => Mode.KeysUnderNotes && Layout.Cover(Mode) == null;
    internal SkinMode Mode { get; private set; } = SkinMode.Default(4);
    protected Sprite? SampleRating { get; private set; }
    private double time;
    private bool[] pressed = [];
    private double[] changed = [];
    private float[] centers = new float[4];
    private Vector2 laneArea = new(-1, -1);
    private bool centered;
    private float scale, hit, origin, total, cut;
    protected float Cut => cut;
    protected float WidthScale { get; private set; } = 1;
    protected float HitShift { get; private set; }
    private float VerticalScale => textures.Mania == null ? scale : laneArea.Y / 480;
    internal float Travel => receptors?.Edge(0) ?? Size.Y *
        Math.Clamp(Mode.HitPosition + HitShift, 24, textures.Mania == null ? 470 : 480) / 480;
    public virtual void ConfigureLanes(float widthPercent, float shift)
    {
        WidthScale = Math.Clamp(widthPercent, 60, 145) / 100f;
        HitShift = Math.Clamp(shift, -120, 60);
        LayoutLanes(force: true);
        RedrawField();
    }
    protected int Direction => Upscroll ? -1 : 1;
    protected bool? DirectionOverride { get; set; }
    internal bool Upscroll => DirectionOverride ?? Mode.UpsideDown;
    // The importer already oriented legacy stage art for the skin's authored direction.
    internal bool FlipManiaStage => textures.Mania != null && Upscroll != Mode.UpsideDown;
    public bool IsUpscroll() => Upscroll;
    public void SetScrollDirection(int index)
    {
        bool? value = index switch { 1 => false, 2 => true, _ => null };
        if (DirectionOverride == value) return;
        DirectionOverride = value;
        OnDirectionChanged();
    }

    protected virtual void OnDirectionChanged() => RedrawField();
    internal float LaneY(float y) => Upscroll ? Size.Y - y : y;

    // Only transform artwork authored in downscroll coordinates. Notes, arrow
    // sprites, labels and HUD use their own upright drawing coordinates.
    internal void MirrorArtwork(bool drawing)
    {
        if (!Upscroll) return;
        if (drawing) Surface.DrawSetTransform(new(0, Size.Y), 0, new(1, -1));
        else Surface.DrawSetTransform(Vector2.Zero);
    }

    internal void DrawDeckLine()
    {
        if (Deck == null) return;
        MirrorArtwork(true);
        Deck.Line(origin, total, Travel);
        MirrorArtwork(false);
    }

    internal void DrawDeckKey(StageKey key, int i, Font font, string caption)
    {
        MirrorArtwork(true);
        Deck!.Key(key with { Upscroll = Upscroll }, i, LaneCenter(i), LaneWidth(i), Travel,
            new Color(Mode.Lanes[i].LightColor), font, caption);
        MirrorArtwork(false);
    }

    private static Color Accent(int i, int keys) => new(keys == 7 && i == 3 ? 0xffda57ffu :
        (keys == 4 ? i == 1 || i == 2 : i % 2 == 1) ? 0x68dcffffu : 0xf5f9ffffu);

    internal virtual void Apply(PreparedSkin skin, float amount, SkinLayout layout, SkinTextures? reference = null)
    {
        textures.Upload(skin, this, reference);
        pressed = new bool[skin.Mode.Keys];
        changed = new double[skin.Mode.Keys];
        Deck = skin.Bms switch
        {
            OrbitArtwork orbit => new OrbitStage(Surface, textures, orbit),
            AerialArtwork aerial => new AerialStage(Surface, textures, aerial),
            GenericArtwork generic => new BmsStage(Surface, textures, generic),
            _ => null
        };
        Mode = skin.Mode;
        SampleRating = skin.Mania?.SampleRating ?? RepresentativeRating();
        if (centers.Length < Mode.Keys) centers = new float[Mode.Keys];
        receptors = Mode.Stage == null ? null : new(Surface, textures, Mode);
        Layout = layout;
        LayoutLanes(force: true);
        SetCut(amount);
    }

    public void SetCut(float value) { cut = value; RedrawField(); }

    public virtual void SetLayout(int top, int bottom, bool center, bool plain, int variant, int tilt = 0)
    {
        Layout = new SkinLayout(top, bottom, center, plain, variant, Tilt: tilt).Limited();
        RedrawField();
    }

    public virtual void ClearSkin()
    {
        runs = default;
        SampleRating = null;
        receptors = null;
        Deck = null;
        textures.Dispose();
        Layout = default;
        Mode = SkinMode.Default(4);
        laneArea = new(-1, -1);
        RedrawField();
    }

    public override void _ExitTree() => textures.Dispose();

    protected void LayoutLanes(bool force = false)
    {
        var area = Size;
        bool center = Layout.Center || FocusLanes;
        if (!force && laneArea == area && centered == center) return;
        laneArea = area;
        centered = center;
        float width = 2 * (Mode.Stage?.Padding ?? 0);
        foreach (var lane in Mode.Lanes) width += lane.Width + lane.Gap;
        width -= Mode.Lanes[^1].Gap;
        (origin, total) = SkinGeometry.Stage(area.X, area.Y / 480 * WidthScale, width,
            center ? null : Mode.ColumnStart, Mode.ColumnRight);
        scale = total / width;
        if (Mode.Stage is { } stage && !center)
            origin = Math.Clamp(origin + stage.OffsetX * scale, 0, Math.Max(0, area.X - total));
        float x = origin + (Mode.Stage?.Padding ?? 0) * scale;
        for (int i = 0; i < Mode.Keys; i++)
        {
            var lane = Mode.Lanes[i];
            centers[i] = x + lane.Width * scale / 2;
            x += (lane.Width + lane.Gap) * scale;
        }
        receptors?.Layout(scale, HitShift);
        hit = LaneY(Travel);
        if (Elements == null && Hud is { } hud)
            hudMeter = SkinMeter.Place(hud, textures, Size.Y, origin, total);
    }

    protected int LaneAt(float position)
    {
        LayoutLanes();
        if (position < origin || position >= origin + total) return -1;
        // A wide scratch and a narrow key share the gap, not the midpoint of their centres.
        if (Deck != null || textures.Mania != null)
        {
            float x = origin;
            for (int i = 0; i < Mode.Keys - 1; i++)
            {
                var lane = Mode.Lanes[i];
                x += (lane.Width + lane.Gap) * scale;
                if (position < x - lane.Gap * scale / 2) return i;
            }
            return Mode.Keys - 1;
        }
        for (int i = 0; i < Mode.Keys - 1; i++)
            if (position < (LaneCenter(i) + LaneCenter(i + 1)) / 2) return i;
        return Mode.Keys - 1;
    }

    internal void BeginField(double seconds, double? beats = null, float laneOpacity = 1)
    {
        time = seconds;
        textures.Beats = beats ?? seconds * 2;
        LayoutLanes();
        Deck?.Frame(origin, total, laneOpacity < 1);
        if (receptors != null)
        {
            receptors.Background(origin, total, time, Layout.Plain, laneOpacity);
            return;
        }
        if (Mode.SolidLanes)
        {
            Surface.DrawRect(new Rect2(origin, 0, total, laneArea.Y), new Color(Mode.Lanes[0].Color));
            return;
        }
        float x = origin;
        foreach (var lane in Mode.Lanes)
        {
            var fill = new Color(lane.Color);
            fill.A *= laneOpacity;
            Surface.DrawRect(new Rect2(x, 0, lane.Width * scale, laneArea.Y), fill);
            x += (lane.Width + lane.Gap) * scale;
        }
        if (Mode.Lines != null)
        {
            x = origin;
            for (int i = 0; i <= Mode.Keys; i++)
            {
                float line = Mode.Lines[i] * scale;
                float gap = i > 0 && textures.Mania != null ? Mode.Lanes[i - 1].Gap * scale : 0;
                if (line > 0) Surface.DrawRect(new Rect2(x - (line + gap) / 2, 0, line, laneArea.Y), new Color(Mode.LineColor));
                if (i < Mode.Keys) x += (Mode.Lanes[i].Width + Mode.Lanes[i].Gap) * scale;
            }
        }
        if (!Layout.Plain && Mode.Left is { } left)
        {
            float w = SideWidth(left);
            textures.Draw(Surface, left, new(origin - w, 0, w, laneArea.Y), time);
        }
        if (!Layout.Plain && Mode.Right is { } right)
            textures.Draw(Surface, right, new(origin + total, 0, SideWidth(right), laneArea.Y), time);
    }

    internal void BarLine(float distance)
    {
        float height = Mode.BarHeight * laneArea.Y / 768;
        var rect = new Rect2(origin, hit - Direction * distance - height / 2, total, height);
        if (Mode.Stage?.TimingLine is { } line) textures.Draw(Surface, line, rect, time, tint: new Color(Mode.BarColor));
        else Surface.DrawRect(rect, new Color(Mode.BarColor));
    }

    internal Sprite? TopCover => Layout.Variant == SkinLayout.HideStageCover ? null : Mode.Top;
    internal Sprite? BottomCover => Layout.Variant == SkinLayout.HideStageCover ? null : Mode.Bottom;

    internal Rect2 TopBounds(Sprite top)
    {
        float height = total * textures.Aspect(top);
        return new(origin, Upscroll ? Size.Y - height : 0, total, height);
    }

    internal Rect2 BottomBounds(Sprite bottom)
    {
        float w = Mode.Centered || receptors != null ? total : textures.LegacyWidth(bottom) * 1.6f * scale;
        float h = textures.Mania == null ? w * textures.Aspect(bottom) :
            textures.LegacyHeight(bottom) * 1.6f * VerticalScale;
        float y = receptors != null ? (Upscroll ? hit : hit - h) : Upscroll ? 0 : Size.Y - h;
        return new(StageCenter - w / 2, y, w, h);
    }

    internal Rect2 HintBounds(Sprite hint)
    {
        float h = textures.LegacyHeight(hint) * VerticalScale;
        return new(origin, hit - h / 2, total, h);
    }

    internal void FinishField(bool showHud = true)
    {
        // Legacy StageBottom and scorebar-bg can be intentional masks over the falling notes.
        if (TopCover is { } top) textures.Draw(Surface, top, TopBounds(top), time, flipY: FlipManiaStage);
        if (BottomCover is { } bottom) textures.Draw(Surface, bottom, BottomBounds(bottom), time, flipY: FlipManiaStage);
        if (Mode.Hint is { } hint) textures.Draw(Surface, hint, HintBounds(hint), time, flipY: FlipManiaStage);
        if (Mode.JudgementLine)
            Surface.DrawRect(new Rect2(origin, hit - 1, total, 2), new Color(Mode.JudgementColor));
        if (showHud && Hud is { } hud) hudMeter.DrawBackdrop(Surface, textures, hud, time);
        DrawCovers(origin, total);
    }

    protected void DrawHudMeter(float health, bool showHealth)
    {
        if (Hud is not { } hud) return;
        if (!showHealth)
        {
            if (textures.Mania == null || hud.BarFill == null) return;
            health = 1;
        }
        if (Elements == null) hudMeter.Draw(this, hud, health, time, null, true);
        else foreach (var item in Elements.Health.Placements)
            hudMeter.Draw(this, hud, health, time, item, true);
    }

    protected void DrawCovers(float x, float width)
    {
        if (Layout.Top == 0 && Layout.Bottom == 0) return;
        float height = Size.Y;
        float top = height * Layout.Top / 100, bottom = height * Layout.Bottom / 100;
        if (top > 0) Surface.DrawRect(new Rect2(x, 0, width, top), Colors.Black);
        if (bottom > 0) Surface.DrawRect(new Rect2(x, height - bottom, width, bottom), Colors.Black);
        if (Layout.Variant == SkinLayout.HideStageCover) return;
        if (top > 0 && Mode.Stage?.TopCover is { } a)
            textures.Draw(Surface, a, new(x, 0, width, top), time, start: 1 - Layout.Top / 100f);
        if (bottom > 0 && Mode.Stage?.BottomCover is { } b)
            textures.Draw(Surface, b, new(x, height - bottom, width, bottom), time, end: Layout.Bottom / 100f);
    }

    private void ImageAt(Sprite sprite, float x, float y, float w, float height = 0, int beat = 0,
        bool flipY = false, float rotation = 0)
    {
        float h = height > 0 ? height : textures.Aspect(sprite) * w;
        textures.Draw(Surface, sprite, new(x - w / 2, y - h / 2, w, h), time, beat, flipY: flipY, rotation: rotation);
    }

    internal float ReceptorLine(int lane) => receptors != null ? LaneY(receptors.Edge(lane)) : hit;

    internal float LaneCenter(int i) => centers[i];

    internal float LaneWidth(int i) => Mode.Lanes[i].Width * scale;

    internal float NoteHeight(int i, Sprite? sprite) => sprite == null ? LaneWidth(i) * .24f :
        (Mode.HeightScale > 0 ? Mode.HeightScale * scale : LaneWidth(i)) * textures.Aspect(sprite);

    internal void LaneLight(int i, bool down)
    {
        var lane = Mode.Lanes[i];
        float x = LaneCenter(i), w = lane.Width * scale;
        bool mania = textures.Mania != null;
        if (mania && (pressed[i] != down || time < changed[i]))
        {
            pressed[i] = down;
            changed[i] = time;
        }
        if (down && Mode.StageLight is { } light)
        {
            if (receptors != null)
            {
                MirrorArtwork(true);
                receptors.Light(i, light, x, w, time);
                MirrorArtwork(false);
                return;
            }
            float height = textures.LegacyHeight(light) * VerticalScale;
            float edge = laneArea.Y * Mode.LightPosition / 480;
            float top = Upscroll ? laneArea.Y - edge : edge - height;
            textures.Draw(Surface, light, new Rect2(x - w / 2, top, w, height),
                mania ? time - changed[i] : time, tint: new Color(lane.LightColor), flipY: FlipManiaStage);
        }
        else if (down && !Mode.SolidLanes)
            Surface.DrawRect(new Rect2(x - w / 2, 0, w, laneArea.Y), new Color(new Color(lane.LightColor), .14f));
    }

    internal Sprite? KeyImage(int i, bool down) => Layout.KeyImage(Mode, i, down);

    internal Rect2 KeyBounds(int i, Sprite? key)
    {
        float x = LaneCenter(i), w = LaneWidth(i);
        if (key == null)
        {
            float height = w * .36f;
            float y = Math.Clamp(Upscroll ? hit - height : hit,
                0, Math.Max(0, laneArea.Y - height));
            return new(x - w * .46f, y, w * .92f, height);
        }
        if (receptors != null)
        {
            var bounds = receptors.KeyBounds(i, x, w);
            return Upscroll ? new(bounds.Position.X, Size.Y - bounds.End.Y, w, bounds.Size.Y) : bounds;
        }
        float h = Mode.Centered ? textures.Aspect(key) * w : textures.LegacyHeight(key) * VerticalScale;
        float top = Mode.Centered ? hit - h / 2 : Upscroll ? 0 : laneArea.Y - h;
        return new(x - w / 2, top, w, h);
    }

    internal void Receptor(int i, bool down)
    {
        var key = KeyImage(i, down);
        var box = KeyBounds(i, key);
        if (key != null)
        {
            if (Mode.Centered && receptors == null)
            {
                if (pressed[i] != down || time < changed[i])
                {
                    pressed[i] = down;
                    changed[i] = time;
                }
                textures.Draw(Surface, key, box, time,
                    cell: key.Columns == 2 ? down ? 1 : 0 : null,
                    trigger: down ? ActorEvent.Press : changed[i] > 0 ? ActorEvent.Lift : ActorEvent.Init,
                    age: time - changed[i]);
            }
            else textures.Draw(Surface, key, box, textures.Mania != null ? time - changed[i] : time,
                flipY: FlipManiaStage);
        }
        else
        {
            Surface.DrawRect(box,
                down ? Accent(i, Mode.Keys) : new Color(0x35466cff));
        }
    }

    // Many mania skins deliberately hide the top judgement with a clear
    // one-pixel sprite. Use another available grade for the editor's example
    // and bounds. Gameplay still picks the actual judgement.
    private Sprite? RepresentativeRating()
    {
        Sprite? first = null;
        if (Mode.Ratings == null) return null;
        foreach (var image in Mode.Ratings)
        {
            if (image == null) continue;
            first ??= image;
            if (textures.LegacyWidth(image) > 2 && textures.LegacyHeight(image) > 2) return image;
        }
        return first;
    }

    private Rect2 RatingBounds(Sprite rating)
    {
        float h = Hud?.Counters is { } counters ? counters.RatingHeight * Size.Y / 480 :
            textures.LegacyHeight(rating) * VerticalScale * (Hud?.OverlayScale ?? 1);
        float w = h / textures.Aspect(rating);
        return new(StageCenter - w / 2, RatingY - h / 2, w, h);
    }

    protected void DrawRating(Sprite rating, double elapsed, bool miss = false)
    {
        var box = RatingBounds(rating);
        var tint = Colors.White;
        if (textures.Mania != null)
        {
            tint.A = ManiaFeedback.Rating(ref box, elapsed, miss);
            if (tint.A <= 0) return;
            if (rating.Frames.Length > 1 && rating.Fps > 0) elapsed *= 20 / rating.Fps;
        }
        if (Elements == null) textures.Draw(this, rating, box, elapsed, tint: tint, loop: false);
        else foreach (var item in Elements.Rating.Placements)
            if (item.Enabled && item.Artwork)
                textures.Draw(this, rating, item.Map(box), elapsed, tint: item.Tint * tint, loop: false);
    }

    protected void DrawWarning()
    {
        if (Hud?.Warning is not { } arrow) return;
        float w = textures.LegacyWidth(arrow) * scale;
        ImageAt(arrow, origin - w / 2, hit, w);
        ImageAt(arrow, origin + total + w / 2, hit, w);
    }

    internal ManiaPanels? CounterPanels => !Layout.Plain && textures.Mania?.Panels is { } panels &&
        Math.Abs(Size.X - (panels.Right + 10) * Size.Y / 768) <= Size.X * .012f &&
        (laneCanvas == null || laneCanvas.Scale == Vector2.One && laneCanvas.Position == Vector2.Zero) ? panels : null;

    private SkinCounterRuns runs;
    internal float AccuracyWidth(string text) => runs.Accuracy.Width(textures, text);

    private SkinCounterRuns PlaceCounters(SkinHud hud, float margin) =>
        SkinCounterRuns.Place(hud, textures, Elements, Size, margin, new(ComboX, ComboY), CounterPanels,
            FocusLanes && Upscroll);

    private protected void ArrangeArtwork(HudLayout widgets, float margin, Sprite? rating, Rect2 stage)
    {
        if (rating != null) widgets.Rating.UseArtwork(RatingBounds(rating));
        if (Hud is not { } hud) return;
        runs = PlaceCounters(hud, margin);
        runs.Arrange(textures, widgets);
        hudMeter = hud.Gauge is { Top: false } && widgets.Health.Anchored
            ? SkinMeter.Place(hud, textures, stage.Size.Y, stage.Position.X, stage.Size.X, stage.Position.Y)
            : SkinMeter.Place(hud, textures, Size.Y, origin, total);
        widgets.Health.UseArtwork(hudMeter.Track);
    }

    protected void DrawCounters(SkinHud hud, string score, string accuracy, string combo, float margin,
        Color? comboTint = null, float zoom = 1)
    {
        var layout = Elements == null ? PlaceCounters(hud, margin) : runs;
        layout.Draw(this, Elements, time, score, accuracy, combo, comboTint, zoom);
    }

    protected void Burst(int milestone, double elapsed)
    {
        if (Hud?.Burst is not { } image || elapsed is < 0 or >= .95 || milestone < 1) return;
        float amount = (float)Math.Min(Math.Min(elapsed / .14, (.95 - elapsed) / .3), 1);
        bool right = Hud.BurstSide == 1 || Hud.BurstSide == 2 && milestone % 2 == 0;
        if (textures.Mania != null)
            elapsed = ManiaFeedback.BurstFrame(image, milestone, Hud.ManiaCombo?.RandomBursts == true);
        float w = textures.LegacyWidth(image) * VerticalScale, h = textures.LegacyHeight(image) * VerticalScale;
        float x = right ? StageRight + (1 - amount) * w : StageLeft - (2 - amount) * w;
        textures.Draw(Surface, image, new(x, Size.Y - h, w, h), elapsed, tint: new Color(1, 1, 1, amount), mirror: right);
    }

    internal void Effect(int i, bool holding, double elapsed, bool roll = false, ActorEvent judgement = ActorEvent.W1,
        float opacity = 1)
    {
        var lane = Mode.Lanes[i];
        var effect = holding ? (roll ? lane.Special?.RollGlow : null) ?? lane.Glow : lane.Flash;
        float width = holding ? lane.GlowWidth : lane.FlashWidth;
        if (effect == null) return;
        float w = (width > 0 ? width : lane.Width) * scale;
        float x = LaneCenter(i), y = ReceptorLine(i);
        if (Mode.Stage is { } stage)
        {
            w = textures.LegacyWidth(effect) * scale * (holding ? stage.GlowScale : stage.FlashScale);
            x += stage.EffectX * scale;
            y += Direction * stage.EffectY * scale;
        }
        float h = w * textures.Aspect(effect);
        var tint = Colors.White;
        tint.A = opacity;
        double frame = elapsed;
        if (textures.Mania != null && !holding)
        {
            tint.A = Math.Clamp((float)((.155 - elapsed) / .09), 0, 1);
            if (effect.Frames.Length > 1 && effect.Fps > 0)
                frame *= Math.Min(60, effect.Frames.Length / .155) / effect.Fps;
        }
        textures.Draw(Surface, effect, new(x - w / 2, y - h / 2, w, h),
            frame, tint: tint, loop: holding, trigger: holding ? ActorEvent.Holding : judgement, age: elapsed);
    }

    internal void DrawNote(int i, float distance, int beat, float? tailDistance = null, bool active = false)
    {
        float end = tailDistance ?? distance;
        DrawNote(i, new NotePlacement(distance, end, Math.Min(distance, end), Math.Max(distance, end), false),
            beat, tailDistance.HasValue, active);
    }

    internal void DrawNote(int i, in NotePlacement path, int beat, bool hold, bool active,
        NoteKind kind = NoteKind.Normal, float shift = 0, float rotation = 0, Color? holdTint = null)
    {
        var lane = Mode.Lanes[i];
        float x = LaneCenter(i) + shift, w = lane.Width * scale;
        float hit = ReceptorLine(i);
        var roll = kind == NoteKind.Roll ? lane.Special : null;
        var special = kind switch
        {
            NoteKind.Mine => lane.Special?.Mine,
            NoteKind.Lift => lane.Special?.Lift,
            NoteKind.Roll => (active ? roll?.ActiveRollHead : null) ?? roll?.RollHead,
            _ => null
        };
        var sprite = special ?? (!hold ? lane.Tap : (active ? lane.ActiveHead : null) ?? lane.Head ?? lane.Tap);
        float h = NoteHeight(i, sprite);
        float center = hit - Direction * (path.Head + (Mode.Centered ? 0 : h / 2));
        var accent = Accent(i, Mode.Keys);
        // Once the tail has passed, only the gripped head remains. A taller
        // cap must not protrude from underneath it while waiting for release.
        if (hold && !(active && path == default))
        {
            var tint = holdTint ?? Colors.White;
            var tail = (active ? roll?.ActiveRollTail : null) ?? roll?.RollTail ?? (active ? lane.ActiveTail : null) ?? lane.Tail;
            var body = (active ? roll?.ActiveRollBody : null) ?? roll?.RollBody ?? (active ? lane.ActiveBody : null) ?? lane.Body;
            bool hidden = Mode.Stage?.HideTail == true;
            float th = hidden ? 0 : tail == null ? h : receptors == null ? NoteHeight(i, tail) : w * textures.Aspect(tail);
            var span = SkinGeometry.Hold(path, w, cut, Mode.Centered ? 0 : h / 2,
                Mode.Centered ? 0 : th / 2, Mode.BodyStart, Mode.BodyStop);
            float visual = hit - Direction * span.Tail;
            float from = hit - Direction * span.Min, to = hit - Direction * span.Max;
            if (span.Max > span.Min)
            {
                var padding = textures.Mania?.HoldPadding;
                bool padded = padding != null && padding.HasGap(i) && path.Min == path.Head &&
                    path.Max == path.Tail && ReferenceEquals(body, lane.Body) && ReferenceEquals(tail, lane.Tail);
                float unit = Mode.HeightScale > 0 ? Mode.HeightScale * scale : w;
                float skip = padded ? padding!.Skip(i, unit, h, span.Max - span.Min) : 0;
                Body(body, lane.BodyStyle, x, Math.Min(from, to), w, Math.Max(from, to), accent, beat,
                    tint, unit, skip, padded && FlipManiaStage);
            }
            if (!hidden && visual >= -th && visual <= laneArea.Y + th)
            {
                if (tail != null)
                    DrawTail(tail, x, visual, w, th, center, beat, path.FlipTail ^ FlipManiaStage, tint,
                        textures.Mania != null && path.Min == path.Head && path.Max == path.Tail);
                else if (!Mode.Centered) Bar(x, visual, w, th, accent * tint);
            }
        }
        if (center < -h || center > laneArea.Y + h) return;
        if (kind != NoteKind.Mine || special != null)
        {
            if (sprite != null) ImageAt(sprite, x, center, w, h, beat, rotation: rotation);
            else Bar(x, center, w, h, accent);
        }
        if (kind != NoteKind.Normal && special == null) DrawMarker(kind, x, center, w);
    }

    // Mask the legacy cap at the head centre as the remaining LN gets short.
    // Crop the corresponding texels, preserving the skin's transparent padding.
    private void DrawTail(Sprite tail, float x, float y, float width, float height, float head,
        int beat, bool flip, Color tint, bool mask)
    {
        float crop = mask ? Math.Max(0, height / 2 - Direction * (head - y)) : 0;
        if (crop >= height) return;
        float top = y - height / 2 + (Upscroll ? crop : 0);
        bool cropStart = Upscroll ^ tail.Flip ^ flip;
        float fraction = crop / height;
        textures.Draw(Surface, tail, new(x - width / 2, top, width, height - crop),
            time, beat, cropStart ? fraction : 0, cropStart ? 1 : 1 - fraction, tint, flipY: flip);
    }

    // Keep non-tap instructions legible even on skins without matching sprites.
    protected void DrawMarker(NoteKind kind, float x, float y, float width)
    {
        float r = Math.Min(width * .22f, 23);
        float stroke = Math.Max(2, r * .2f);
        var center = new Vector2(x, y);
        Surface.DrawCircle(center, r + 2, new Color(0x0b142affu), antialiased: true);
        if (kind == NoteKind.Mine)
        {
            Surface.DrawCircle(center, r, new Color(0xf34964ffu), antialiased: true);
            float d = r * .48f;
            Surface.DrawLine(new(x - d, y - d), new(x + d, y + d), Colors.White, stroke, true);
            Surface.DrawLine(new(x - d, y + d), new(x + d, y - d), Colors.White, stroke, true);
        }
        else if (kind == NoteKind.Lift)
        {
            float d = r * .55f;
            Surface.DrawLine(new(x, y + d), new(x, y - d), Colors.White, stroke, true);
            Surface.DrawLine(new(x, y - d), new(x - d, y), Colors.White, stroke, true);
            Surface.DrawLine(new(x, y - d), new(x + d, y), Colors.White, stroke, true);
        }
        else if (kind == NoteKind.Roll)
        {
            for (int i = -1; i <= 1; i++)
            {
                float dx = i * r * .48f;
                Surface.DrawLine(new(x + dx - r * .15f, y + r * .43f), new(x + dx + r * .15f, y - r * .43f),
                    new Color(0xffcc54ffu), stroke, true);
            }
        }
    }

    private void Bar(float x, float y, float w, float h, Color color)
    {
        Surface.DrawRect(new Rect2(x - w * .47f, y - h / 2, w * .94f, h), color);
        Surface.DrawRect(new Rect2(x - w * .47f, y + h * .22f, w * .94f, h * .28f), color.Darkened(.23f));
    }

    private void Body(Sprite? sprite, int style, float x, float y, float w, float end, Color accent, int beat,
        Color tint, float unit, float skip, bool mirror)
    {
        // Subtracting a large offscreen portion from the full height can erase
        // the visible part after a Quaver teleport. Clip each endpoint first.
        float from = Math.Max(y, 0), to = Math.Min(end, laneArea.Y);
        float visible = to - from;
        if (visible <= 0) return;
        if (sprite == null)
        {
            Surface.DrawRect(new Rect2(x - w * .39f, from, w * .78f, visible), new Color(accent * tint, .54f));
            return;
        }
        var rect = new Rect2(x - w / 2, from, w, visible);
        bool flip = sprite.Flip ^ mirror;
        float offset = flip ? end - to : from - y;
        float tile = textures.Aspect(sprite) * unit;
        if (style == 0 || tile < 1 || visible / tile > 512)
        {
            float h = end - y;
            textures.Draw(Surface, sprite, rect, time, beat, offset / h, (offset + visible) / h, tint, flipY: mirror);
            return;
        }
        // Only consume blank rows. Keep the tile scale and the actual tail position.
        float center = (y + end) / 2;
        float phase = style switch
        {
            2 => sprite.Flip ? y - to : from - end,
            3 => offset + Math.Min(skip, Math.Max(0, tile - (end - y))),
            4 => tile / 2 + (sprite.Flip ? center - to : from - center),
            _ => offset
        };
        phase = Mathf.PosMod(phase, tile);
        if (!mirror && visible >= tile * 6 && textures.TryRepeatBody(Surface, sprite, rect, time, beat, tile, phase, tint)) return;
        float used = 0;
        for (int i = 0; used < visible && i < 514; i++)
        {
            float length = Math.Min(tile - phase, visible - used);
            float top = rect.Position.Y + (flip ? visible - used - length : used);
            textures.Draw(Surface, sprite, new(rect.Position.X, top, w, length), time, beat,
                phase / tile, (phase + length) / tile, tint, flipY: mirror);
            phase = 0;
            used += length;
        }
    }
}
