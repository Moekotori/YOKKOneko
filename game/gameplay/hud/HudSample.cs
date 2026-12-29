using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// A silent, deterministic sample. Only the note motion is animated. Keeping the
// numbers still makes it easy to select a counter while editing.
public partial class HudSample : PlayField
{
    private string[] labels = [];
    private double seconds = .36;
    private BmsLayout bms;
    protected override int LaneCount => labels.Length == 0 ? 4 : labels.Length;
    internal bool PlainHud => HasSkin && Layout.Plain;

    public override void _Ready()
    {
        base._Ready();
        SetProcessInput(false);
        Score.Text = "0756320";
        Accuracy.Text = "98.65%";
        GetNode<Label>("Ceiling").Text = "MAX  99.27%";
        Combo.Text = "128";
        Rating.Text = "MAX";
        Rating.SelfModulate = PlayCounters.GradeColor(0);
        Difference!.Sample();
        GetNode<ProgressBar>("Progress").Value = .54;
        GetNode<ProgressBar>("Health").Value = .83;
        GetNode<Label>("Clock").Text = "1:24  /  2:36";
        GetNode<GradeTally>("Grades").Sample();
        SampleRail(GetNode<HitErrorBar>("HitError"));
    }

    internal override void PrepareCopy(Control control)
    {
        switch (control)
        {
            case KeyStrip strip: strip.Bind(labels); break;
            case ScoreDifference board: board.Sample(); break;
            case GradeTally tally: tally.Sample(); break;
            case HitErrorBar rail: SampleRail(rail); break;
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationTranslationChanged || !IsNodeReady()) return;
        foreach (var item in Widgets.Difference.Placements)
            ((ScoreDifference)item.Node).Sample();
    }

    private static void SampleRail(HitErrorBar bar)
    {
        var rules = new JudgementRules(JudgementProfile.Preset(JudgeStyle.OsuLazer));
        bar.UpdateMarks(rules, [
            new(280, 46, Grade.Great, TimingEdge.Press, false),
            new(540, -66, Grade.Good, TimingEdge.Press, false),
            new(970, -9, Grade.Perfect, TimingEdge.Press, false),
            new(1310, 24, Grade.Perfect, TimingEdge.Tail, false),
            new(1530, -25, Grade.Great, TimingEdge.Press, false),
            new(1820, 6, Grade.Perfect, TimingEdge.Press, false),
            new(1980, -12.5, Grade.Perfect, TimingEdge.Press, false)
        ], 2000);
    }

    public void Setup(int[] keys, int trackWidth, int line)
    {
        if (keys.Length != labels.Length)
        {
            bms = default;
            if (HasSkin) PrepareSkin(null, 0, default, null);
        }
        labels = Array.ConvertAll(keys, key => OS.GetKeycodeString((Key)key).ToUpperInvariant());
        Widgets.BindKeys(labels);
        ConfigureLanes(trackWidth, line);
        RedrawField();
    }

    internal void Preview(RoundSkinPreview next, StageClearance? measured, PlayField? paused = null)
    {
        bms = next.Chart.Bms;
        if (paused != null) paused.ShareAppearance(this);
        else PrepareSkin(next.Skin, next.Cut, next.Layout, measured);
        RedrawField();
    }

    public override void SetHudLayout(Godot.Collections.Dictionary settings, string title = "", string version = "")
    {
        base.SetHudLayout(settings, title, version);
        UpdateHudVisibility(true, true);
        Widgets.Rating.Show(true);
        readouts.Sample(LaneCount);
        RedrawField();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || !GetWindow().HasFocus()) return;
        seconds += delta;
        RedrawField();
    }

    public override void _Draw()
    {
        Widgets.DrawStyles(true, true, true);
        if (!HasSkin || labels.Length == 0) return;
        DrawHudMeter(.83f, true);
        bmsHud?.Readouts(null);
        bmsHud?.Gauges(.83f, .54f, true);
        bmsHud?.Result("128", "MAX", Grade.Perfect, BmsMotion.Still, true);
        if (Hud is { } hud) DrawCounters(hud, "0756320", "98.65%", "128", ScoreMargin);
        if (SampleRating is { } rating) DrawRating(rating, .09);
    }

    private void SampleKeys(int mask, float line = 0)
    {
        if (ShowKeys) Widgets.ShowKeys(mask);
        if (Widgets.Flow.AnyEnabled)
            foreach (var item in Widgets.Flow.Placements)
                if (item.Enabled) ((KeyFlow)item.Node).Sample(seconds, labels.Length, mask, line);
    }

    protected override void DrawLanes()
    {
        int count = labels.Length;
        if (count == 0) return;
        if (HasSkin)
        {
            SampleKeys(SkinDemo.Draw(this, seconds, .83f, labels, bms));
            return;
        }
        int mask = 0;
        float w = DefaultStage.Column(count, Size.X, WidthScale);
        float left = (Size.X - w * count) / 2, line = DefaultStage.Line(Size.Y, HitShift);
        Surface.DrawRect(new(left - 9, 0, w * count + 18, Size.Y), DefaultStage.Gutter);
        var font = GetThemeDefaultFont();
        for (int i = 0; i < count; i++)
        {
            int stripe = ScratchTrack.Stripe(bms, i, count);
            float x = left + i * w;
            Surface.DrawRect(new(x + 1, 0, w - 2, Size.Y), stripe % 2 == 0 ? DefaultStage.Ink : new Color(0x192e50ffu));
            Color accent = DefaultStage.Accent(stripe, bms.IsScratch(i), bms.Manual || bms.Double);
            float time = SkinDemo.DefaultPhase(seconds, i);
            float head = time * (line + 370) - 48;
            float second = (float)((time + .53) % 1) * (line + 370) - 48;
            bool hold = i % 3 == 1;
            bool held = hold && head >= line && head < line + 195;
            bool down = held || head >= line && head < line + 55 || second >= line && second < line + 55;
            if (down) mask |= 1 << i;
            float pixelsPerMs = (line + 370) * SkinDemo.DefaultSpeed / 1000;
            float lastTap = Math.Max(head >= line ? head - line : -1, second >= line ? second - line : -1);
            bool release = hold && head >= line + 195;
            float age = (release ? head - line - 195 : lastTap) / pixelsPerMs;
            MirrorArtwork(true);
            DefaultStage.Receptor(Surface, x, w, line, accent, down, release ? age : age - 55 / pixelsPerMs);
            DefaultStage.Hit(Surface, x, w, line, accent, age, release);
            if (hold && head < line + 195)
            {
                float tail = head - 195;
                Surface.DrawRect(new(x + 12, tail, w - 24, Math.Min(head, line) - tail), new Color(accent, held ? .9f : .51f));
                Surface.DrawRect(new(x + 7, tail - 6, w - 14, 12), accent);
            }
            if (head <= line || held) Tap(x, Math.Min(line, head), w, held ? Colors.White : accent);
            if (second <= line) Tap(x, second, w, accent);
            if (bms.IsScratch(i)) ScratchTrack.Draw(Surface, x, line, w, 0, down);
            MirrorArtwork(false);
            if (labels[i].Length == 0) continue;
            int px = Math.Min(labels[i].Length > 3 ? 22 : 35, (int)(w * .36f));
            Surface.DrawString(font, new(x, LaneY(line) + (Upscroll ? -47 : 71)), labels[i], HorizontalAlignment.Center,
                w, px, down ? DefaultStage.Ink : Colors.White);
        }
        SampleKeys(mask, line);
        DrawCovers(left, w * count);
    }

    private void Tap(float x, float y, float w, Color accent)
    {
        Surface.DrawRect(new(x + 5, y - 14, w - 10, 28), accent);
        Surface.DrawRect(new(x + 5, y - 14, w - 10, 6), new Color(Colors.White, .78f));
    }
}
