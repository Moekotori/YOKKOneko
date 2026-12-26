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
    private bool custom;
    private BmsHud? bmsHud;
    internal Rect2 BackgroundFrame => bmsHud is { Background: var area } && area.HasArea()
        ? new(Position + area.Position, area.Size) : default;
    internal Rect2 BgaFrame => bmsHud is { BgaFrame: var area } && area.HasArea()
        ? new(Position + area.Position, area.Size) : default;
    private int burstMilestone;
    private double burstTime;
    private string scoreText = "", accuracyText = "", comboText = "";
    internal void PrepareSkin(PreparedSkin? skin, float cut, SkinLayout layout)
    {
        custom = skin != null;
        previousCount = -1;
        if (skin != null)
        {
            bmsHud?.Restore();
            Apply(skin, cut, layout);
            bmsHud = layout.Plain ? null : Deck switch
            {
                AerialStage aerial => new AerialHud(this, aerial),
                BmsStage => new GenericHud(this),
                _ => null
            };
        }
        else
        {
            ClearSkin();
            SetLayout(layout.Top, layout.Bottom, layout.Center, layout.Plain, 0);
            SetCut(cut);
        }
        ArrangeHud();
    }

    public override void ClearSkin()
    {
        bmsHud?.Restore();
        bmsHud = null;
        custom = false;
        base.ClearSkin();
    }

    public override void _Ready() => Resized += ArrangeHud;

    private void ArrangeHud()
    {
        if (custom) LayoutLanes();
        float center = custom ? StageCenter : Size.X / 2;
        Combo.Position = new((custom && !Layout.Plain ? ComboX : center) - Combo.Size.X / 2,
            custom && !Layout.Plain ? ComboY - Combo.Size.Y / 2 : Size.Y / 2 - 230);
        Rating.Position = new(center - Rating.Size.X / 2,
            custom && !Layout.Plain ? RatingY - Rating.Size.Y / 2 : Size.Y / 2 - 120);
        Countdown.Position = new(center - Countdown.Size.X / 2, Size.Y / 2 - Countdown.Size.Y / 2);
        if (bmsHud != null && Deck != null)
        {
            bmsHud.Arrange(StageLeft, StageRight, Travel);
            return;
        }
        // Some 7K skins put the stage on the left edge. Keep the song and speed widgets off it.
        bool move = custom && StageLeft < 490 && Size.X - StageRight > 520;
        float x = move ? Math.Min(Size.X - 480, StageRight + Size.Y * .22f) : 70;
        float titleY = !custom ? 65 : move ? Size.Y * .16f : Math.Max(65, ScoreBarHeight + 14);
        foreach (string name in new[] { "Heading", "Version", "Modifiers", "Speed", "Retry" })
        {
            var control = GetNode<Control>(name);
            float y = name switch
            {
                "Heading" => titleY, "Version" => titleY + 69, "Modifiers" => titleY + 132,
                "Speed" => Size.Y - (move ? 360 : 218), _ => Size.Y - (move ? 292 : 150)
            };
            control.Position = new(x, y);
        }
    }

    private readonly Key[][] bindings = new Key[PlayChart.MaxLanes + 1][];
    public void BindKeys(int[] row) => bindings[row.Length] = Array.ConvertAll(row, key => (Key)key);
    public int ScratchAxis { get; set; } = -1;
    private readonly ScratchControls scratch = new();
    private static readonly Color[] Grades = [new("87fff1"), new("80ccff"), new("ffcb64"),
        new("c6a3ff"), new("ff985f"), new("ff7699")];
    private Sprite? SkinRating(PlayFrame judge)
    {
        if (!custom || Layout.Plain || Mode.Ratings is not { Length: 6 } ratings) return null;
        if (Mode.Stage != null)
        {
            if (judge.Rules.Family == JudgeFamily.Quaver) return ratings[(int)judge.LastGrade];
            if (judge.Rules.Family != JudgeFamily.Neko) return null;
            return judge.LastGrade switch
            {
                Grade.Perfect => ratings[1] ?? ratings[0], Grade.Great => ratings[2],
                Grade.Good => ratings[3], _ => ratings[5]
            };
        }
        if (judge.Rules.Family == JudgeFamily.Osu) return ratings[(int)judge.LastGrade];
        if (judge.Rules.Family != JudgeFamily.Neko) return null;
        return judge.LastGrade switch
        {
            Grade.Perfect => ratings[0] ?? ratings[1], Grade.Great => ratings[1] ?? ratings[2],
            Grade.Good => ratings[3] ?? ratings[4], _ => ratings[5]
        };
    }
    private static readonly Color Mint = new("60f3e0"), Pink = new("ff86ad"), Sky = new("96cbff");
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
    private int previousCount, previousCombo, lastRate, lastHealth;
    private Label modifiers = null!;
    private TimingReadout timing = null!;
    private string codes = "";
    private float Width => Math.Min((keys.Length == 4 ? 154 : keys.Length > 8 ? 1050f / keys.Length : 120) *
        WidthScale, Size.X / Math.Max(1, keys.Length));
    private float Left => (Size.X - Width * keys.Length) / 2;
    private float Line => Size.Y * (ManiaScroll.DefaultHitFraction + HitShift / 480f);
    [Export] public Label Score { get; set; } = null!;
    [Export] public Label Accuracy { get; set; } = null!;
    [Export] public Label Combo { get; set; } = null!;
    [Export] public Label Rating { get; set; } = null!;
    [Export] public Label Countdown { get; set; } = null!;
    private readonly ScrollSpeedBridge scroll = new();
    public ScrollSpeedBridge ScrollSettings() => scroll;

    public void Activate(PlayBridge source)
    {
        bridge = source;
        font = GetThemeDefaultFont();
        var play = source.Live!;
        modifiers = GetNode<Label>("Modifiers");
        codes = string.Join("  ", play.Mods.Acronyms);
        if (play.Rules.Profile != JudgementProfile.Default)
            codes = play.Rules.Label + (codes.Length == 0 ? "" : "\n" + codes);
        lastRate = -1;
        foreach (var child in GetChildren())
            if (child is Control control && control.Name != "Pause")
                control.Visible = !play.Mods.IsCinema;
        bmsHud?.Activate();
        timing = GetNode<TimingReadout>("Timing");
        timing.Reset(source.OutputFallback);
        keys = bindings[play.Chart.Keys];
        scratch.Reset(play.Chart.Bms, ScratchAxis, bridge, contacts);
        captions = Array.ConvertAll(keys, k => (int)k is >= 33 and <= 126
            ? ((char)k).ToString() : OS.GetKeycodeString(k).ToUpperInvariant());
        contacts.Reset();
        previousCount = -1;
        burstMilestone = play.Result.Combo / 100;
        burstTime = double.NegativeInfinity;
        lastCountdown = -1;
        countdownStepMs = play.ResumeLeadMs > 0 ? play.ResumeLeadMs / 3d : 500;
        Show();
        QueueRedraw();
    }

    internal void DeviceEdge(long at, int lane, bool down)
    {
        if (!IsVisibleInTree() || bridge?.Live is not { HasRecordedInput: false } play ||
            (uint)lane >= play.Chart.Keys) return;
        if (play.Chart.Bms.Manual) scratch.Update(at);
        if (contacts.Changed(lane, down)) bridge.InputAt(at, lane, down);
    }

    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey or InputEventScreenTouch or InputEventMouseButton or InputEventJoypadMotion)) return;
        long at = Stopwatch.GetTimestamp();
        if (!IsVisibleInTree() || bridge?.Live == null) return;
        if (e is InputEventScreenTouch { Pressed: true } tap && bmsHud?.PauseAt(tap.Position, StageRight) == true)
        {
            GetViewport().SetInputAsHandled();
            bridge.PauseRound();
            return;
        }
        if (bridge.Live.HasRecordedInput) return;
        if (bridge.Live.Chart.Bms.Manual) scratch.Update(at);
        int lane;
        bool down, changed;
        if (e is InputEventKey key)
        {
            if (key.Echo) return;
            lane = Array.IndexOf(keys, key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode);
            if (lane < 0) return;
            down = key.Pressed;
            changed = (bridge.RawMask & (1 << lane)) == 0 && contacts.KeyChanged(lane, down);
        }
        else if (e is InputEventScreenTouch touch)
        {
            int target = -1;
            if (touch.Pressed && !touch.Canceled)
            {
                float position = (GetGlobalTransformWithCanvas().AffineInverse() * touch.Position).X;
                target = custom ? LaneAt(position) : Mathf.FloorToInt((position - Left) / Width);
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

    private int lastCountdown;
    private double countdownStepMs;
    internal void ReleaseIdleScratch(long now) => scratch.Update(now);
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || bridge?.Live is not { } play) return;
        if (play.Mods.IsCinema) return;
        if (bridge.ShowTiming) timing.Present(play.Timing, play.HasRecordedInput, RawInputActive());
        var result = play.Result;
        int rate = (int)Math.Round(play.Rate * 100);
        int count = result.Count + result.HoldDrops + result.EmptyPresses;
        int health = (int)Math.Round(play.Health * 100);
        if (modifiers.Visible && (lastRate != rate || play.ShowHealth && (previousCount != count || lastHealth != health)))
        {
            lastRate = rate;
            lastHealth = health;
            modifiers.Text = play.Mods.IsEmpty ? codes : $"{codes}    {play.Rate:F2}×";
            if (play.ShowHealth)
                modifiers.Text += $"\nHP  {play.Health:P0}" + (play.Lives > 0 ? $"    +{play.Lives}" : "");
        }
        if (previousCount != count || previousCombo != result.Combo)
        {
            int milestone = result.Combo / 100;
            if (milestone > burstMilestone) burstTime = play.LastHitMs;
            burstMilestone = milestone;
            previousCount = count;
            previousCombo = result.Combo;
            Score.Text = scoreText = play.Score.ToString("D7");
            Accuracy.Text = accuracyText = FormattableString.Invariant($"{result.Accuracy * 100:F2}%");
            Combo.Text = comboText = result.Combo == 0 ? "" : result.Combo.ToString();
            Score.Visible = !custom || Hud?.Score == null;
            Accuracy.Visible = Score.Visible || Hud?.Score?.Glyphs[10] == null || Hud.Score.Glyphs[11] == null;
            Combo.Visible = !custom || Hud?.Combo == null && (Deck == null || Layout.Plain);
            Rating.Text = play.LastName;
            Rating.SelfModulate = Grades[(int)play.LastGrade];
        }
        Rating.Visible = play.JudgementTimeMs - play.LastHitMs < 440 && SkinRating(play) == null
            && (Deck == null || Layout.Plain || !Deck.HasRating(play));
        int countdown = Math.Min(3, (int)Math.Ceiling(play.CountdownMs / countdownStepMs));
        if (countdown != lastCountdown)
        {
            lastCountdown = countdown;
            Countdown.Text = countdown == 0 ? "" : countdown.ToString();
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (bridge?.Live is not { } play) return;
        if (play.Mods.IsCinema) return;
        float w = Width, x0 = Left, line = Line;
        double now = play.DisplayTimeMs;
        // Visual calibration shifts the scrolling chart. Feedback starts on
        // the first frame containing the press or result, at either offset sign.
        double feedback = play.JudgementTimeMs;
        // Scale distance from the judgement line, never the audio or input timeline.
        float travel = custom ? Travel : line;
        float speed = scroll.Current.PixelsPerMs(Size.Y) / (float)play.Rate;
        var view = play.Scroll;
        float padding = custom ? 128 : 20;
        view.BeginFrame(now, speed, travel - Size.Y - padding, travel + padding);
        var mask = ManiaVisibilityPolicyResolver.Resolve(play.Mods, play.Result.Combo);
        bridge.LatchReceptors();
        if (custom)
        {
            bmsHud?.Draw(StageLeft, StageRight, Math.Clamp(now / Math.Max(1, play.Chart.EndMs), 0, 1));
            BeginField(Math.Max(0, now) / 1000, play.Chart.Timing.EffectBeat(now));
            Textures.Signals?.Round(play, now, Textures.Beats);
            if (Mode.BarHeight > 0 && (Mode.BarColor & 255) != 0)
                foreach (float distance in view.VisibleBars()) BarLine(distance);
            Deck?.Line(StageLeft, StageRight - StageLeft, travel);
            for (int i = 0; i < keys.Length; i++)
            {
                ref readonly var lane = ref play.Lane(i);
                bool down = play.ReceptorLit(i);
                if (Deck != null)
                    Deck.Key(play, i, LaneCenter(i), LaneWidth(i), travel, new Color(Mode.Lanes[i].LightColor), font, captions[i]);
                else
                {
                    LaneLight(i, down);
                    if (KeysBehind) Receptor(i, down);
                }
                var notes = play.Chart.Lane(i);
                foreach (int n in view.VisibleNotes(i, lane.First, lane.HeldEnd))
                {
                    if (lane.Visibility.Hidden(n)) continue;
                    ref readonly var note = ref notes[n];
                    bool active = n < lane.HeldEnd || lane.Visibility.HeldAhead(n);
                    DrawNote(i, view.Project(note, active), note.BeatColor, note.IsHold, active, note.Kind);
                }
                if (Deck == null && !KeysBehind) Receptor(i, down);
            }
            DrawMask(mask, StageLeft, StageRight - StageLeft, travel, Mode.UpsideDown);
            if (!Layout.Plain) Deck?.Gauge(StageLeft, StageRight - StageLeft, travel, play);
            FinishField((float)play.Health);
            Burst(burstMilestone, (feedback - burstTime) / 1000);
            if (play.CountdownMs > 0) DrawWarning();
            for (int i = 0; i < keys.Length; i++)
            {
                double age = (feedback - play.Lane(i).HitMs) / 1000;
                if (age >= 0 && age < (Mode.Lanes[i].Flash?.EffectDuration ?? .155))
                    Effect(i, false, age, judgement: ActorEvent.W1 + (int)play.Lane(i).HitGrade);
                if (play.Lane(i).Holding)
                {
                    int index = play.Lane(i).HeldEnd - 1;
                    var notes = play.Chart.Lane(i);
                    Effect(i, true, age, (uint)index < notes.Length && notes[index].Kind == NoteKind.Roll);
                }
            }
            double elapsed = feedback - play.LastHitMs;
            if (elapsed is >= 0 and < 440 && SkinRating(play) is { } rating)
                DrawRating(rating, elapsed / 1000);
            if (!Layout.Plain) Deck?.Result(play, comboText, StageCenter, StageRight - StageLeft, travel);
            if (Hud is { } hud) DrawCounters(hud, scoreText, accuracyText, comboText, 30);
            if (bmsHud == null || bmsHud.ShowTopProgress) DrawProgress(now, play.Chart.EndMs);
            return;
        }
        DrawRect(new(x0 - 9, 0, keys.Length * w + 18, Size.Y), new Color("081631df"));
        for (int i = 0; i < keys.Length; i++)
        {
            int mirror = ScratchTrack.Stripe(play.Chart.Bms, i, keys.Length);
            var fill = play.Chart.Bms.IsScratch(i) ? new Color("391930") : new Color(mirror % 2 == 0 ? "122344" : "192e50");
            DrawRect(new(x0 + i * w + 1, 0, w - 2, Size.Y), fill);
            if (play.Chart.Bms.Double && i == keys.Length / 2)
                DrawRect(new(x0 + i * w - 2, 0, 4, Size.Y), new Color("8194b8"));
        }
        if (play.Chart.Timing.HasExplicitBars)
            foreach (float distance in view.VisibleBars())
                DrawRect(new(x0, line - distance - 1, keys.Length * w, 2), new Color(0xb9d9ff42u));
        for (int i = 0; i < keys.Length; i++)
        {
            float x = x0 + i * w;
            bool disc = play.Chart.Bms.IsScratch(i);
            int mirror = ScratchTrack.Stripe(play.Chart.Bms, i, keys.Length);
            Color accent = disc ? ScratchTrack.Accent : play.Chart.Bms.Manual || play.Chart.Bms.Double
                ? (mirror % 2 == 0 ? Colors.AliceBlue : Sky) : mirror == 3 ? Pink : mirror == 1 ? Mint : Sky;
            ref readonly var lane = ref play.Lane(i);
            bool down = play.ReceptorLit(i);
            if (down) DrawRect(new(x, 0, w, line), new Color(accent, 0.15f));
            DrawRect(new(x + 4, line + 14, w - 8, 88), new Color(accent, down ? 1f : 0.19f));
            DrawRect(new(x + 4, line + 99, w - 8, 4), accent);
            DrawRect(new(x, line - 3, w, 6), Colors.White);
            if (disc) ScratchTrack.Draw(this, x, line, w, feedback - Math.Max(lane.PressMs, lane.HitMs), down);
            var notes = play.Chart.Lane(i);
            foreach (int n in view.VisibleNotes(i, lane.First, lane.HeldEnd))
            {
                if (lane.Visibility.Hidden(n)) continue;
                ref readonly var note = ref notes[n];
                bool holding = n < lane.HeldEnd || lane.Visibility.HeldAhead(n);
                var path = view.Project(note, holding);
                float head = line - path.Head;
                if (note.IsHold)
                {
                    var span = SkinGeometry.Hold(path, w, Cut);
                    float top = Math.Max(0, line - span.Max), bottom = Math.Min(Size.Y, line - span.Min);
                    if (bottom > top)
                    {
                        // A reversing hold crosses its own lit key, which uses the lane colour.
                        var body = holding && span.Min < 0 ? accent.Lightened(.50f) : accent;
                        DrawRect(new(x + 12, top, w - 24, bottom - top), new Color(body, holding ? 0.9f : 0.51f));
                    }
                    float end = line - span.Tail;
                    if (end >= -6 && end <= Size.Y + 6) DrawRect(new(x + 7, end - 6, w - 14, 12), accent);
                }
                if (head < -14 || head > Size.Y + 14) continue;
                if (note.Kind != NoteKind.Mine)
                {
                    DrawRect(new(x + 5, head - 14, w - 10, 28), holding ? Colors.White : accent);
                    DrawRect(new(x + 5, head - 14, w - 10, 6), new Color(Colors.White, 0.78f));
                }
                if (note.Kind != NoteKind.Normal) DrawMarker(note.Kind, x + w / 2, head, w);
            }
            float flash = 1 - (float)(feedback - lane.PressMs) / 155;
            if (flash > 0)
            {
                DrawRect(new(x, line - 65, w, 76), new Color(accent, flash * 0.45f));
                DrawRect(new(x, line - 9, w, 18), new Color(Colors.White, flash));
            }
            // Reverse notes travel across the key caps. Keep the binding readable
            // without hiding the incoming note behind an opaque receptor.
            int size = captions[i].Length <= 3 ? 35 : captions[i].Length <= 5 ? 23 : 16;
            if (disc || keys.Length > 8) size = Math.Min(size, Math.Clamp((int)(w * .35f), 12, 27));
            if (!down && play.Chart.Timing.NeedsVisibilityIndex)
                DrawStringOutline(font, new(x, line + 71), captions[i], HorizontalAlignment.Center, w,
                    size, 3, new Color("122344"));
            DrawString(font, new(x, line + 71), captions[i], HorizontalAlignment.Center, w,
                size, down && !disc ? new Color("122344") : Colors.White);
        }
        DrawMask(mask, x0, keys.Length * w, line, false);
        DrawCovers(x0, keys.Length * w);
        DrawProgress(now, play.Chart.EndMs);
    }

    private void DrawMask(ManiaVisibilityPolicy mask, float x, float width, float height, bool upsideDown)
    {
        if (mask.Mode == ManiaVisibilityMode.None) return;
        bool reverse = mask.CoverDirection == ManiaCoverDirection.AgainstScroll;
        void Band(float offset, float size, float alpha)
        {
            float y = reverse ? height - offset - size : offset;
            if (upsideDown) y = Size.Y - y - size;
            DrawRect(new(x, y, width, size), new Color(.03f, .07f, .14f, alpha));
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

    private void DrawProgress(double now, int endMs) =>
        DrawRect(new(0, 0, Size.X * (float)Math.Clamp(now / Math.Max(1, endMs), 0, 1), 7), Mint);
}
