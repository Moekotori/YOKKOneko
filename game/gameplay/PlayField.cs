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
    private int burstMilestone;
    private double burstTime;
    private string scoreText = "", accuracyText = "", comboText = "";
    internal void PrepareSkin(PreparedSkin? skin, float cut, SkinLayout layout)
    {
        custom = skin != null;
        if (skin != null) Apply(skin, cut, layout);
        else
        {
            SetLayout(layout.Top, layout.Bottom, layout.Center, layout.Plain, 0);
            SetCut(cut);
        }
        ArrangeHud();
    }

    public override void _Ready() => Resized += ArrangeHud;

    private void ArrangeHud()
    {
        if (custom) LayoutLanes();
        float center = custom ? StageCenter : Size.X / 2;
        Combo.Position = new(center - Combo.Size.X / 2,
            custom && !Layout.Plain ? ComboY - Combo.Size.Y / 2 : Size.Y / 2 - 230);
        Rating.Position = new(center - Rating.Size.X / 2,
            custom && !Layout.Plain ? RatingY - Rating.Size.Y / 2 : Size.Y / 2 - 120);
        Countdown.Position = new(center - Countdown.Size.X / 2, Size.Y / 2 - Countdown.Size.Y / 2);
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

    private Key[] four = [], seven = [];
    public void BindKeys(int[] fourKeys, int[] sevenKeys)
    {
        four = Array.ConvertAll(fourKeys, key => (Key)key);
        seven = Array.ConvertAll(sevenKeys, key => (Key)key);
    }
    private static readonly Color[] Grades = [new("87fff1"), new("80ccff"), new("ffcb64"),
        new("c6a3ff"), new("ff985f"), new("ff7699")];
    private Sprite? SkinRating(Judgement judge)
    {
        if (!custom || Layout.Plain || Mode.Ratings is not { Length: 6 } ratings) return null;
        if (judge.Rules.Family == JudgeFamily.Osu) return ratings[(int)judge.LastGrade];
        if (judge.Rules.Family != JudgeFamily.Neko) return null;
        return judge.LastGrade switch
        {
            Grade.Perfect => ratings[0] ?? ratings[1], Grade.Great => ratings[1] ?? ratings[2],
            Grade.Good => ratings[3] ?? ratings[4], _ => ratings[5]
        };
    }
    private static readonly Color Mint = new("60f3e0"), Pink = new("ff86ad"), Sky = new("96cbff");
    private readonly int[] fingers = new int[32], held = new int[7];
    private readonly bool[] keyboard = new bool[7];
    private IRoundKeyboard? device;
    private int rawMask;
    public bool RawInputActive() => rawMask != 0;
    public bool LanePressed(int lane) =>
        (uint)lane < keys.Length && bridge?.Live is { } play && play.IsDown(lane);
    public string KeyboardStatus() => !RawInputEnabled ? "disabled" : device?.Status ?? "not-bound";
    public bool RawInputEnabled { get; set; } = true;
    internal void ConnectKeyboard(IRoundKeyboard source)
    {
        device?.Dispose();
        device = source;
    }

    internal void EndCapture()
    {
        device?.End();
        rawMask = 0;
    }

    public override void _ExitTree()
    {
        device?.Dispose();
        device = null;
        base._ExitTree();
    }

    internal void DrainKeyboard(long until)
    {
        if (rawMask == 0 || device == null) return;
        if (device.Overflowed)
        {
            EndCapture();
            GD.PushWarning("Lane input stream interrupted. Paused to clear held keys.");
            bridge.InputInterrupted();
            return;
        }
        while (rawMask != 0 && device.TryRead(until, out var edge))
        {
            keyboard[edge.Lane] = edge.Down;
            Dispatch(edge.Timestamp, edge.Lane, edge.Down);
        }
    }
    private readonly double[] flashes = new double[7];
    private PlayBridge bridge = null!;
    private Key[] keys = [];
    private Font font = null!;
    private string[] captions = [];
    private int previousCount, previousCombo, lastRate;
    private Label modifiers = null!;
    private string codes = "";
    private float Width => Math.Min((keys.Length == 4 ? 154 : 120) * WidthScale, Size.X / Math.Max(1, keys.Length));
    private float Left => (Size.X - Width * keys.Length) / 2;
    private float Line => Size.Y * (ManiaScroll.DefaultHitFraction + HitShift / 480f);
    [Export] public Label Score { get; set; } = null!;
    [Export] public Label Accuracy { get; set; } = null!;
    [Export] public Label Combo { get; set; } = null!;
    [Export] public Label Rating { get; set; } = null!;
    [Export] public Label Countdown { get; set; } = null!;
    private ManiaScroll scroll = new(ManiaScroll.Default);
    public double[] SpeedRange(bool cmod) =>
        [new ManiaScroll(ManiaScroll.Minimum).Display(cmod), new ManiaScroll(ManiaScroll.Maximum).Display(cmod),
            cmod ? 1 : ManiaScroll.Step, cmod ? 10 : 1];
    public double ScrollSpeed() => scroll.Speed;
    public void RestoreScrollSpeed(double value) => scroll = new ManiaScroll(value);
    public double DisplaySpeed(bool cmod) => scroll.Display(cmod);
    public void SetScrollSpeed(double value, bool cmod) => scroll = ManiaScroll.FromDisplay(value, cmod);

    public void Activate(PlayBridge source)
    {
        bridge = source;
        font = GetThemeDefaultFont();
        var play = source.Live!;
        modifiers = GetNode<Label>("Modifiers");
        codes = string.Join("  ", play.Mods.Acronyms);
        if (play.Profile != JudgementProfile.Default)
            codes = play.Judge.Rules.Label + (codes.Length == 0 ? "" : "\n" + codes);
        lastRate = -1;
        foreach (var child in GetChildren())
            if (child is Control control && control.Name != "Pause")
                control.Visible = !play.Mods.IsCinema;
        keys = play.Chart.Keys == 4 ? four : seven;
        captions = Array.ConvertAll(keys, k => (int)k is >= 33 and <= 126
            ? ((char)k).ToString() : OS.GetKeycodeString(k).ToUpperInvariant());
        Array.Fill(fingers, -1);
        Array.Clear(held);
        Array.Clear(keyboard);
        EndCapture();
        if (RawInputEnabled && device != null && !play.HasRecordedInput)
            rawMask = device.Begin(Array.ConvertAll(keys, k => (int)k));
        Array.Fill(flashes, double.NegativeInfinity);
        previousCount = -1;
        burstMilestone = play.Judge.Result.Combo / 100;
        burstTime = double.NegativeInfinity;
        lastCountdown = -1;
        Show();
        QueueRedraw();
    }

    public override void _Input(InputEvent e)
    {
        long at = Stopwatch.GetTimestamp();
        if (!IsVisibleInTree() || bridge?.Live == null || bridge.Live.HasRecordedInput) return;
        DrainKeyboard(at);
        if (bridge.Live == null) return;
        int lane;
        bool down;
        if (e is InputEventKey key)
        {
            if (key.Echo) return;
            lane = Array.IndexOf(keys, key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode);
            if (lane < 0) return;
            if ((rawMask & (1 << lane)) != 0)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Pressed == keyboard[lane]) return;
            keyboard[lane] = down = key.Pressed;
        }
        else if (e is InputEventScreenTouch touch && (uint)touch.Index < fingers.Length)
        {
            down = touch.Pressed && !touch.Canceled;
            lane = fingers[touch.Index];
            if (down)
            {
                if (lane >= 0) return;
                float position = (GetGlobalTransformWithCanvas().AffineInverse() * touch.Position).X;
                lane = custom ? LaneAt(position) : Mathf.FloorToInt((position - Left) / Width);
                if ((uint)lane >= keys.Length) return;
                fingers[touch.Index] = lane;
            }
            else
            {
                if (lane < 0) return;
                fingers[touch.Index] = -1;
            }
        }
        else return;
        GetViewport().SetInputAsHandled();
        Dispatch(at, lane, down);
    }

    private void Dispatch(long at, int lane, bool down)
    {
        if (down ? ++held[lane] == 1 : --held[lane] == 0)
        {
            bridge.InputAt(at, lane, down);
            if (down && bridge.Live != null) flashes[lane] = bridge.Live.DisplayTimeMs;
        }
    }

    private int lastCountdown;
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || bridge?.Live is not { } play) return;
        if (play.Mods.IsCinema) return;
        var judge = play.Judge;
        var result = judge.Result;
        int rate = (int)Math.Round(play.Rate * 100);
        int count = result.Count + result.HoldDrops + result.EmptyPresses;
        if (lastRate != rate || previousCount != count && judge.Health.Enabled)
        {
            lastRate = rate;
            modifiers.Text = play.Mods.IsEmpty ? codes : $"{codes}    {play.Rate:F2}×";
            if (judge.Health.Enabled)
                modifiers.Text += $"\nHP  {judge.Health.Value:P0}" + (judge.Health.Lives > 0 ? $"    +{judge.Health.Lives}" : "");
        }
        if (previousCount != count || previousCombo != result.Combo)
        {
            int milestone = result.Combo / 100;
            if (milestone > burstMilestone) burstTime = judge.LastHitMs;
            burstMilestone = milestone;
            previousCount = count;
            previousCombo = result.Combo;
            Score.Text = scoreText = judge.Score.ToString("D7");
            Accuracy.Text = accuracyText = FormattableString.Invariant($"{result.Accuracy * 100:F2}%");
            Combo.Text = comboText = result.Combo == 0 ? "" : result.Combo.ToString();
            Score.Visible = !custom || Hud?.Score == null;
            Accuracy.Visible = Score.Visible || Hud?.Score?.Glyphs[10] == null || Hud.Score.Glyphs[11] == null;
            Combo.Visible = !custom || Hud?.Combo == null;
            Rating.Text = judge.LastName;
            Rating.SelfModulate = Grades[(int)judge.LastGrade];
        }
        Rating.Visible = play.DisplayTimeMs - judge.LastHitMs < 440 && SkinRating(judge) == null;
        int countdown = (int)Math.Ceiling(play.CountdownMs / 500);
        if (countdown != lastCountdown)
        {
            lastCountdown = countdown;
            Countdown.Text = countdown == 0 ? "" : Math.Min(countdown, 3).ToString();
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (bridge?.Live is not { } play) return;
        if (play.Mods.IsCinema) return;
        float w = Width, x0 = Left, line = Line;
        double now = play.DisplayTimeMs;
        // Scale distance from the judgement line, never the audio or input timeline.
        float travel = custom ? Travel : line;
        float speed = scroll.PixelsPerMs(Size.Y) / (float)play.Rate;
        var view = play.Scroll;
        float padding = custom ? 128 : 20;
        view.BeginFrame(now, speed, travel - Size.Y - padding, travel + padding);
        var mask = ManiaVisibilityPolicyResolver.Resolve(play.Mods, play.Judge.Result.Combo);
        if (custom)
        {
            BeginField(Math.Max(0, now) / 1000);
            if (Mode.BarHeight > 0 && (Mode.BarColor & 255) != 0)
                foreach (float distance in view.VisibleBars()) BarLine(distance);
            for (int i = 0; i < keys.Length; i++)
            {
                bool down = play.IsDown(i);
                LaneLight(i, down);
                if (KeysBehind) Receptor(i, down);
                var notes = play.Chart.Lane(i);
                int first = notes.Length - play.Judge.Remaining(i).Length;
                int heldEnd = play.Judge.HeldEndIndex(i);
                foreach (int n in view.VisibleNotes(i, first, heldEnd))
                {
                    if (play.Judge.Hidden(i, n)) continue;
                    ref readonly var note = ref notes[n];
                    bool active = n < heldEnd || play.Judge.HeldAhead(i, n);
                    DrawNote(i, view.Project(note, active), note.BeatColor, note.IsHold, active, note.Kind);
                }
                if (!KeysBehind) Receptor(i, down);
            }
            DrawMask(mask, StageLeft, StageRight - StageLeft, travel, Mode.UpsideDown);
            FinishField((float)play.Judge.Health.Value);
            Burst(burstMilestone, (now - burstTime) / 1000);
            if (play.CountdownMs > 0) DrawWarning();
            for (int i = 0; i < keys.Length; i++)
            {
                double age = (now - play.LastPressHit(i)) / 1000;
                if (age is >= 0 and < .155) Effect(i, false, age);
                if (play.Judge.Holding(i)) Effect(i, true, age);
            }
            double elapsed = now - play.Judge.LastHitMs;
            if (elapsed is >= 0 and < 440 && SkinRating(play.Judge) is { } rating)
                DrawRating(rating, elapsed / 1000);
            if (Hud is { } hud)
            {
                DrawDigits(hud.Score, scoreText, Size.X - 30, Size.Y * .055f, 1, true);
                DrawDigits(hud.Score, accuracyText, Size.X - 30, Size.Y * .115f, .64f, true);
                DrawDigits(hud.Combo, comboText, StageCenter, ComboY, hud.OverlayScale);
            }
            DrawProgress(now, play.Chart.EndMs);
            return;
        }
        DrawRect(new(x0 - 9, 0, keys.Length * w + 18, Size.Y), new Color("081631df"));
        for (int i = 0; i < keys.Length; i++)
        {
            int mirror = Math.Min(i, keys.Length - 1 - i);
            DrawRect(new(x0 + i * w + 1, 0, w - 2, Size.Y), new Color(mirror % 2 == 0 ? "122344" : "192e50"));
        }
        if (play.Chart.Timing.HasExplicitBars)
            foreach (float distance in view.VisibleBars())
                DrawRect(new(x0, line - distance - 1, keys.Length * w, 2), new Color(0xb9d9ff42u));
        for (int i = 0; i < keys.Length; i++)
        {
            float x = x0 + i * w;
            int mirror = Math.Min(i, keys.Length - 1 - i);
            Color accent = mirror == 3 ? Pink : mirror == 1 ? Mint : Sky;
            bool down = play.IsDown(i);
            if (down) DrawRect(new(x, 0, w, line), new Color(accent, 0.15f));
            DrawRect(new(x + 4, line + 14, w - 8, 88), new Color(accent, down ? 1f : 0.19f));
            DrawRect(new(x + 4, line + 99, w - 8, 4), accent);
            DrawRect(new(x, line - 3, w, 6), Colors.White);
            var notes = play.Chart.Lane(i);
            int first = notes.Length - play.Judge.Remaining(i).Length;
            int heldEnd = play.Judge.HeldEndIndex(i);
            foreach (int n in view.VisibleNotes(i, first, heldEnd))
            {
                if (play.Judge.Hidden(i, n)) continue;
                ref readonly var note = ref notes[n];
                bool holding = n < heldEnd || play.Judge.HeldAhead(i, n);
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
            float flash = 1 - (float)(now - flashes[i]) / 155;
            if (flash > 0)
            {
                DrawRect(new(x, line - 65, w, 76), new Color(accent, flash * 0.45f));
                DrawRect(new(x, line - 9, w, 18), new Color(Colors.White, flash));
            }
            // Reverse notes travel across the key caps. Keep the binding readable
            // without hiding the incoming note behind an opaque receptor.
            int size = captions[i].Length <= 3 ? 35 : captions[i].Length <= 5 ? 23 : 16;
            if (!down && play.Chart.Timing.NeedsVisibilityIndex)
                DrawStringOutline(font, new(x, line + 71), captions[i], HorizontalAlignment.Center, w,
                    size, 3, new Color("122344"));
            DrawString(font, new(x, line + 71), captions[i], HorizontalAlignment.Center, w,
                size, down ? new Color("122344") : Colors.White);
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
