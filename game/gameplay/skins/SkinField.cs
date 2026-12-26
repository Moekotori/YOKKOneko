using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// All coordinates come from presentation data. No input handling or judgement here.
public partial class SkinField : Control
{
    private readonly SkinTextures textures = new();
    private ReceptorField? receptors;
    internal SkinTextures Textures => textures;
    private protected IBmsStage? Deck { get; private set; }
    protected SkinLayout Layout { get; private set; }
    protected bool FocusLanes { get; set; }
    protected SkinHud? Hud => Layout.Plain ? null : Mode.Hud;
    protected float StageCenter => origin + total / 2;
    protected float StageLeft => origin;
    protected float StageRight => origin + total;
    protected float ComboY => PositionY(Hud?.ComboPosition ?? 160);
    protected float ComboX => StageCenter + (Hud?.Counters?.ComboX ?? 0) * scale;
    protected float RatingY => PositionY(Mode.ScorePosition);
    protected float ScoreBarHeight => Hud?.ScoreBar is { } bar ?
        Math.Min(textures.LegacyHeight(bar), 90) * Size.Y / 480 : 0;
    private float PositionY(float y) => Size.Y * (Mode.UpsideDown ? 480 - y : y) / 480;
    private LaneCover? Cover => Mode.Covers is { } covers && Layout.Variant > 0 &&
        Layout.Variant <= covers.Length ? covers[Layout.Variant - 1] : null;
    protected bool KeysBehind => Mode.KeysUnderNotes && Cover == null;
    protected SkinMode Mode { get; private set; } = SkinMode.Default(4);
    private double time;
    private bool[] pressed = [];
    private double[] changed = [];
    private float scale, hit, origin, total, cut;
    protected float Cut => cut;
    protected float WidthScale { get; private set; } = 1;
    protected float HitShift { get; private set; }
    protected float Travel => receptors?.Edge(0) ?? Size.Y * Math.Clamp(Mode.HitPosition + HitShift, 24, 470) / 480;
    public void ConfigureLanes(float widthPercent, float shift)
    {
        WidthScale = Math.Clamp(widthPercent, 60, 145) / 100f;
        HitShift = Math.Clamp(shift, -120, 60);
        LayoutLanes();
        QueueRedraw();
    }
    private int Direction => Mode.UpsideDown ? -1 : 1;
    private static Color Accent(int i, int keys) => new(keys == 7 && i == 3 ? 0xffda57ffu :
        (keys == 4 ? i == 1 || i == 2 : i % 2 == 1) ? 0x68dcffffu : 0xf5f9ffffu);

    internal void Apply(PreparedSkin skin, float amount, SkinLayout layout)
    {
        textures.Upload(skin, this);
        pressed = new bool[skin.Mode.Keys];
        changed = new double[skin.Mode.Keys];
        Deck = skin.Bms switch
        {
            AerialArtwork aerial => new AerialStage(this, textures, aerial),
            GenericArtwork generic => new BmsStage(this, textures, generic),
            _ => null
        };
        Mode = skin.Mode;
        receptors = Mode.Stage == null ? null : new(this, textures, Mode);
        Layout = layout;
        LayoutLanes();
        SetCut(amount);
    }

    public void SetCut(float value) { cut = value; QueueRedraw(); }

    public void SetLayout(int top, int bottom, bool center, bool plain, int variant)
    {
        Layout = new SkinLayout(top, bottom, center, plain, variant).Limited();
        QueueRedraw();
    }

    public Color ResultHeadingColor() => !Layout.Plain && Mode.Menus?.Theme?.ResultText is uint c ? new Color(c) : Colors.White;
    public int ResultHeadingSize() => Layout.Plain ? 0 : Mode.Menus?.Theme?.Pages?.ResultTitleSize ?? 0;
    public bool HasResultBackdrop() => !Layout.Plain && Mode.Menus?.Theme?.Results != null;

    public Texture2D? InterfaceTexture(string name)
    {
        if (Layout.Plain || Mode.Menus is not { } menus) return null;
        if (name == "results" && menus.Theme?.Results != null) return MenuArtwork.Background(textures, menus.Theme.Results);
        return textures.Single(name switch
        {
            "pause" => menus.Pause, "resume" => menus.Resume, "retry" => menus.Retry,
            "quit" => menus.Quit, "results" => menus.Results, "title" => menus.ResultsTitle,
            "again" => menus.ResultsRetry, "back" => menus.Back, "fail" => menus.Fail, _ => null
        }, name is not ("pause" or "results" or "fail"));
    }

    public virtual void ClearSkin()
    {
        receptors = null;
        Deck = null;
        textures.Dispose();
        Mode = SkinMode.Default(4);
        QueueRedraw();
    }

    public override void _ExitTree() => textures.Dispose();

    protected void LayoutLanes()
    {
        float width = 2 * (Mode.Stage?.Padding ?? 0);
        foreach (var lane in Mode.Lanes) width += lane.Width + lane.Gap;
        width -= Mode.Lanes[^1].Gap;
        (origin, total) = SkinGeometry.Stage(Size.X, Size.Y / 480 * WidthScale, width,
            Layout.Center || FocusLanes ? null : Mode.ColumnStart, Mode.ColumnRight);
        scale = total / width;
        if (Mode.Stage is { } stage && !Layout.Center && !FocusLanes)
            origin = Math.Clamp(origin + stage.OffsetX * scale, 0, Math.Max(0, Size.X - total));
        receptors?.Layout(scale, HitShift);
        hit = Travel;
        if (Mode.UpsideDown) hit = Size.Y - hit;
    }

    protected int LaneAt(float position)
    {
        LayoutLanes();
        if (position < origin || position >= origin + total) return -1;
        // A wide scratch and a narrow key share the gap, not the midpoint of their centres.
        if (Deck != null)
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

    protected void BeginField(double seconds, double? beats = null)
    {
        time = seconds;
        textures.Beats = beats ?? seconds * 2;
        LayoutLanes();
        Deck?.Frame(origin, total);
        if (receptors != null)
        {
            receptors.Background(origin, total, time, Layout.Plain);
            return;
        }
        float x = origin;
        foreach (var lane in Mode.Lanes)
        {
            DrawRect(new Rect2(x, 0, lane.Width * scale, Size.Y), new Color(lane.Color));
            x += (lane.Width + lane.Gap) * scale;
        }
        if (Mode.Lines != null)
        {
            x = origin;
            for (int i = 0; i <= Mode.Keys; i++)
            {
                float line = Mode.Lines[i] * scale;
                if (line > 0) DrawRect(new Rect2(x - line / 2, 0, line, Size.Y), new Color(Mode.LineColor));
                if (i < Mode.Keys) x += (Mode.Lanes[i].Width + Mode.Lanes[i].Gap) * scale;
            }
        }
        if (!Layout.Plain && Mode.Left is { } left)
        {
            float w = textures.LegacyWidth(left) * scale;
            textures.Draw(this, left, new(origin - w, 0, w, Size.Y), time);
        }
        if (!Layout.Plain && Mode.Right is { } right)
            textures.Draw(this, right, new(origin + total, 0, textures.LegacyWidth(right) * scale, Size.Y), time);
    }

    protected void BarLine(float distance)
    {
        float height = Mode.BarHeight * Size.Y / 768;
        var rect = new Rect2(origin, hit - Direction * distance - height / 2, total, height);
        if (Mode.Stage?.TimingLine is { } line) textures.Draw(this, line, rect, time, tint: new Color(Mode.BarColor));
        else DrawRect(rect, new Color(Mode.BarColor));
    }

    protected void FinishField(float health)
    {
        // Legacy StageBottom and scorebar-bg can be intentional masks over the falling notes.
        if (Layout.Variant != SkinLayout.HideStageCover && Mode.Top is { } top)
            ImageAt(top, StageCenter, total * textures.Aspect(top) / 2, total);
        if (Layout.Variant != SkinLayout.HideStageCover && Mode.Bottom is { } bottom)
        {
            float w = Mode.Centered || receptors != null ? total : textures.LegacyWidth(bottom) * 1.6f * scale;
            float h = w * textures.Aspect(bottom);
            ImageAt(bottom, StageCenter, receptors != null ? hit - h / 2 : Mode.UpsideDown ? h / 2 : Size.Y - h / 2,
                w, h);
        }
        if (Mode.Hint is { } hint) ImageAt(hint, StageCenter, hit, total, textures.LegacyHeight(hint) * scale);
        if (Mode.JudgementLine)
            DrawRect(new Rect2(origin, hit - 1, total, 2), new Color(Mode.JudgementColor));
        if (Hud?.ScoreBar is { } bg)
            textures.Draw(this, bg, new(0, 0, textures.LegacyWidth(bg) * Size.Y / 480,
                textures.LegacyHeight(bg) * Size.Y / 480), time);
        if (Hud?.BarFill is { } fill)
        {
            float unit = Size.Y / 768;
            var rect = new Rect2(5 * unit, 16 * unit, textures.LegacyWidth(fill) * unit * 1.6f * health,
                textures.LegacyHeight(fill) * unit * 1.6f);
            textures.Draw(this, fill, rect, time, endX: health);
            var marker = (health < .2f ? Hud.Critical : null) ?? (health < .5f ? Hud.Danger : null) ?? Hud.Marker;
            if (marker != null)
                ImageAt(marker, rect.End.X, rect.GetCenter().Y, textures.LegacyWidth(marker) * unit * 1.6f);
        }
        if (Hud?.Gauge is { } gauge) receptors?.Gauge(gauge, origin, total, health, time);
        DrawCovers(origin, total);
    }

    protected void DrawCovers(float x, float width)
    {
        float top = Size.Y * Layout.Top / 100, bottom = Size.Y * Layout.Bottom / 100;
        if (top > 0) DrawRect(new Rect2(x, 0, width, top), Colors.Black);
        if (bottom > 0) DrawRect(new Rect2(x, Size.Y - bottom, width, bottom), Colors.Black);
        if (Layout.Variant == SkinLayout.HideStageCover) return;
        if (top > 0 && Mode.Stage?.TopCover is { } a)
            textures.Draw(this, a, new(x, 0, width, top), time, start: 1 - Layout.Top / 100f);
        if (bottom > 0 && Mode.Stage?.BottomCover is { } b)
            textures.Draw(this, b, new(x, Size.Y - bottom, width, bottom), time, end: Layout.Bottom / 100f);
    }

    private void ImageAt(Sprite sprite, float x, float y, float w, float height = 0, int beat = 0, bool flipY = false)
    {
        float h = height > 0 ? height : textures.Aspect(sprite) * w;
        textures.Draw(this, sprite, new(x - w / 2, y - h / 2, w, h), time, beat, flipY: flipY);
    }

    protected float LaneCenter(int i)
    {
        float x = origin + (Mode.Stage?.Padding ?? 0) * scale;
        for (int j = 0; j < i; j++) x += (Mode.Lanes[j].Width + Mode.Lanes[j].Gap) * scale;
        return x + Mode.Lanes[i].Width * scale / 2;
    }

    protected float LaneWidth(int i) => Mode.Lanes[i].Width * scale;

    protected void LaneLight(int i, bool down)
    {
        var lane = Mode.Lanes[i];
        float x = LaneCenter(i), w = lane.Width * scale;
        if (down && Mode.StageLight is { } light)
        {
            if (receptors != null) { receptors.Light(i, light, x, w, time); return; }
            float height = textures.LegacyHeight(light) * scale;
            float edge = Size.Y * Mode.LightPosition / 480;
            float top = Mode.UpsideDown ? Size.Y - edge : edge - height;
            textures.Draw(this, light, new Rect2(x - w / 2, top, w, height), time, tint: new Color(lane.LightColor));
        }
        else if (down) DrawRect(new Rect2(x - w / 2, 0, w, Size.Y), new Color(new Color(lane.LightColor), .14f));
    }

    protected void Receptor(int i, bool down)
    {
        var lane = Mode.Lanes[i];
        float x = LaneCenter(i), w = lane.Width * scale;
        var key = down ? Cover?.Pressed[i] ?? lane.Pressed ?? lane.Key : Cover?.Idle[i] ?? lane.Key;
        if (key != null)
        {
            if (receptors != null) { receptors.Key(i, key, x, w, time); return; }
            float h = Mode.Centered ? textures.Aspect(key) * w : textures.LegacyHeight(key) * scale;
            if (Mode.Centered)
            {
                if (pressed[i] != down || time < changed[i])
                {
                    pressed[i] = down;
                    changed[i] = time;
                }
                textures.Draw(this, key, new Rect2(x - w / 2, hit - h / 2, w, h), time,
                    cell: key.Columns == 2 ? down ? 1 : 0 : null,
                    trigger: down ? ActorEvent.Press : changed[i] > 0 ? ActorEvent.Lift : ActorEvent.Init,
                    age: time - changed[i]);
            }
            else ImageAt(key, x, Mode.UpsideDown ? h / 2 : Size.Y - h / 2, w, h);
        }
        else
        {
            DrawRect(new Rect2(x - w * .46f, hit, w * .92f, w * .36f),
                down ? Accent(i, Mode.Keys) : new Color(0x35466cff));
        }
    }

    protected void DrawRating(Sprite rating, double elapsed)
    {
        float h = Hud?.Counters is { } counters ? counters.RatingHeight * Size.Y / 480 :
            textures.LegacyHeight(rating) * scale * (Hud?.OverlayScale ?? 1);
        float w = h / textures.Aspect(rating);
        textures.Draw(this, rating, new Rect2(StageCenter - w / 2, RatingY - h / 2, w, h), elapsed, loop: false);
    }

    protected void DrawWarning()
    {
        if (Hud?.Warning is not { } arrow) return;
        float w = textures.LegacyWidth(arrow) * scale;
        ImageAt(arrow, origin - w / 2, hit, w);
        ImageAt(arrow, origin + total + w / 2, hit, w);
    }

    protected void DrawCounters(SkinHud hud, string score, string accuracy, string combo, float margin)
    {
        DrawDigits(hud.Score, score, Size.X - margin, Size.Y * .055f, hud.Counters?.ScoreScale ?? 1, true);
        DrawDigits(hud.Score, accuracy, Size.X - margin, Size.Y * .115f, hud.Counters?.AccuracyScale ?? .64f, true);
        DrawDigits(hud.Combo, combo, ComboX, ComboY, hud.OverlayScale);
    }

    private bool DrawDigits(DigitFont? font, string text, float x, float y, float factor, bool right = false) =>
        font != null && SkinDigits.Draw(this, textures, font, text, x, y, factor * Size.Y / 480, right, time);

    protected void Burst(int milestone, double elapsed)
    {
        if (Hud?.Burst is not { } image || elapsed is < 0 or >= .95 || milestone < 1) return;
        float amount = (float)Math.Min(Math.Min(elapsed / .14, (.95 - elapsed) / .3), 1);
        bool right = Hud.BurstSide == 1 || Hud.BurstSide == 2 && milestone % 2 == 0;
        float w = textures.LegacyWidth(image) * scale, h = textures.LegacyHeight(image) * scale;
        float x = right ? StageRight + (1 - amount) * w : StageLeft - (2 - amount) * w;
        textures.Draw(this, image, new(x, Size.Y - h, w, h), elapsed, tint: new Color(1, 1, 1, amount), mirror: right);
    }

    protected void Effect(int i, bool holding, double elapsed, bool roll = false, ActorEvent judgement = ActorEvent.W1)
    {
        var lane = Mode.Lanes[i];
        var effect = holding ? (roll ? lane.Special?.RollGlow : null) ?? lane.Glow : lane.Flash;
        float width = holding ? lane.GlowWidth : lane.FlashWidth;
        if (effect == null) return;
        float w = (width > 0 ? width : lane.Width) * scale;
        float x = LaneCenter(i), y = receptors?.Edge(i) ?? hit;
        if (Mode.Stage is { } stage)
        {
            w = textures.LegacyWidth(effect) * scale * (holding ? stage.GlowScale : stage.FlashScale);
            x += stage.EffectX * scale;
            y += stage.EffectY * scale;
        }
        float h = w * textures.Aspect(effect);
        textures.Draw(this, effect, new(x - w / 2, y - h / 2, w, h),
            elapsed, loop: holding, trigger: holding ? ActorEvent.Holding : judgement, age: elapsed);
    }

    protected void DrawNote(int i, float distance, int beat, float? tailDistance = null, bool active = false)
    {
        float end = tailDistance ?? distance;
        DrawNote(i, new NotePlacement(distance, end, Math.Min(distance, end), Math.Max(distance, end), false),
            beat, tailDistance.HasValue, active);
    }

    protected void DrawNote(int i, in NotePlacement path, int beat, bool hold, bool active, NoteKind kind = NoteKind.Normal)
    {
        var lane = Mode.Lanes[i];
        float x = LaneCenter(i), w = lane.Width * scale;
        float size = Mode.HeightScale > 0 ? Mode.HeightScale * scale : w;
        float hit = receptors?.Edge(i) ?? this.hit;
        var roll = kind == NoteKind.Roll ? lane.Special : null;
        var special = kind switch
        {
            NoteKind.Mine => lane.Special?.Mine,
            NoteKind.Lift => lane.Special?.Lift,
            NoteKind.Roll => (active ? roll?.ActiveRollHead : null) ?? roll?.RollHead,
            _ => null
        };
        var sprite = special ?? (!hold ? lane.Tap : (active ? lane.ActiveHead : null) ?? lane.Head ?? lane.Tap);
        float h = sprite == null ? w * .24f : size * textures.Aspect(sprite);
        float center = hit - Direction * (path.Head + (Mode.Centered ? 0 : h / 2));
        var accent = Accent(i, Mode.Keys);
        if (hold)
        {
            var tail = (active ? roll?.ActiveRollTail : null) ?? roll?.RollTail ?? (active ? lane.ActiveTail : null) ?? lane.Tail;
            var body = (active ? roll?.ActiveRollBody : null) ?? roll?.RollBody ?? (active ? lane.ActiveBody : null) ?? lane.Body;
            bool hidden = Mode.Stage?.HideTail == true;
            float th = hidden ? 0 : tail == null ? h : (receptors == null ? size : w) * textures.Aspect(tail);
            var span = SkinGeometry.Hold(path, w, cut, Mode.Centered ? 0 : h / 2,
                Mode.Centered ? 0 : th / 2, Mode.BodyStart, Mode.BodyStop);
            float visual = hit - Direction * span.Tail;
            float from = hit - Direction * span.Min, to = hit - Direction * span.Max;
            if (span.Max > span.Min)
                Body(body, lane.BodyStyle,
                    x, Math.Min(from, to), w, Math.Max(from, to), accent, beat);
            if (!hidden && visual >= -th && visual <= Size.Y + th)
            {
                if (tail != null) ImageAt(tail, x, visual, w, th, beat, path.FlipTail);
                else if (!Mode.Centered) Bar(x, visual, w, th, accent);
            }
        }
        if (center < -h || center > Size.Y + h) return;
        if (kind != NoteKind.Mine || special != null)
        {
            if (sprite != null) ImageAt(sprite, x, center, w, h, beat);
            else Bar(x, center, w, h, accent);
        }
        if (kind != NoteKind.Normal && special == null) DrawMarker(kind, x, center, w);
    }

    // Keep non-tap instructions legible even on skins without matching sprites.
    protected void DrawMarker(NoteKind kind, float x, float y, float width)
    {
        float r = Math.Min(width * .22f, 23);
        float stroke = Math.Max(2, r * .2f);
        var center = new Vector2(x, y);
        DrawCircle(center, r + 2, new Color(0x0b142affu), antialiased: true);
        if (kind == NoteKind.Mine)
        {
            DrawCircle(center, r, new Color(0xf34964ffu), antialiased: true);
            float d = r * .48f;
            DrawLine(new(x - d, y - d), new(x + d, y + d), Colors.White, stroke, true);
            DrawLine(new(x - d, y + d), new(x + d, y - d), Colors.White, stroke, true);
        }
        else if (kind == NoteKind.Lift)
        {
            float d = r * .55f;
            DrawLine(new(x, y + d), new(x, y - d), Colors.White, stroke, true);
            DrawLine(new(x, y - d), new(x - d, y), Colors.White, stroke, true);
            DrawLine(new(x, y - d), new(x + d, y), Colors.White, stroke, true);
        }
        else if (kind == NoteKind.Roll)
        {
            for (int i = -1; i <= 1; i++)
            {
                float dx = i * r * .48f;
                DrawLine(new(x + dx - r * .15f, y + r * .43f), new(x + dx + r * .15f, y - r * .43f),
                    new Color(0xffcc54ffu), stroke, true);
            }
        }
    }

    private void Bar(float x, float y, float w, float h, Color color)
    {
        DrawRect(new Rect2(x - w * .47f, y - h / 2, w * .94f, h), color);
        DrawRect(new Rect2(x - w * .47f, y + h * .22f, w * .94f, h * .28f), color.Darkened(.23f));
    }

    private void Body(Sprite? sprite, int style, float x, float y, float w, float end, Color accent, int beat)
    {
        // Subtracting a large offscreen portion from the full height can erase
        // the visible part after a Quaver teleport. Clip each endpoint first.
        float from = Math.Max(y, 0), to = Math.Min(end, Size.Y);
        float visible = to - from;
        if (visible <= 0) return;
        if (sprite == null)
        {
            DrawRect(new Rect2(x - w * .39f, from, w * .78f, visible), new Color(accent, .54f));
            return;
        }
        var rect = new Rect2(x - w / 2, from, w, visible);
        float offset = sprite.Flip ? end - to : from - y;
        float tile = textures.Aspect(sprite) * (Mode.HeightScale > 0 ? Mode.HeightScale * scale : w);
        if (style == 0 || tile < 1 || visible / tile > 512)
        {
            float h = end - y;
            textures.Draw(this, sprite, rect, time, beat, offset / h, (offset + visible) / h);
            return;
        }
        // RepeatBottom (3), used by Percy skins, keeps the first transparent rows at the visual tail.
        float center = (y + end) / 2;
        float phase = style switch
        {
            2 => sprite.Flip ? y - to : from - end,
            4 => tile / 2 + (sprite.Flip ? center - to : from - center),
            _ => offset
        };
        phase = Mathf.PosMod(phase, tile);
        float used = 0;
        for (int i = 0; used < visible && i < 514; i++)
        {
            float length = Math.Min(tile - phase, visible - used);
            float top = rect.Position.Y + (sprite.Flip ? visible - used - length : used);
            textures.Draw(this, sprite, new(rect.Position.X, top, w, length), time, beat,
                phase / tile, (phase + length) / tile);
            phase = 0;
            used += length;
        }
    }
}
