using System;
using System.Globalization;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Extra readouts only format visible values. The clock follows chart time,
// including replay seeks, and the progress gauge retains the visual offset.
internal sealed class HudReadouts(HudLayout layout) : IDisposable
{
    private readonly HudMetrics metrics = new(layout);
    private int lastMaximum = -1;
    private bool belowTarget;
    internal HitErrorBar HitError => (HitErrorBar)layout.HitError.Node;
    private double lastHealth = -1;
    private int lastSecond = -1;
    private bool drawProgress, drawHealth, drawClock, drawGrades, drawHitError;
    private static readonly Color Mint = new("60f3e0"), LowHealth = new("ff6695");

    public void Track(HudTrack info)
    {
        metrics.Track = info;
        if (layout.Track.AnyEnabled) layout.Track.Text(info.Title + "\n" + info.Version);
    }

    public void Show(bool enabled, bool showHealth)
    {
        metrics.Show(enabled);
        layout.Ceiling.Show(enabled);
        layout.Track.Show(enabled);
        drawGrades = layout.Grades.Show(enabled);
        drawHitError = layout.HitError.Show(enabled);
        drawClock = layout.Clock.Show(enabled);
        drawProgress = layout.Progress.Show(enabled);
        drawHealth = layout.Health.Show(enabled && showHealth);
        lastSecond = -1;
        lastHealth = -1;
    }

    public void Sample(int keys) => metrics.Sample(keys);
    public void Dispose() => metrics.Dispose();

    public void Present(PlayFrame play, bool changed, bool reset)
    {
        metrics.Present(play, reset);
        if (drawGrades && changed)
            foreach (var item in layout.Grades.Placements)
                if (item.Enabled) ((GradeTally)item.Node).Present(play, reset);
        if (drawHitError)
            foreach (var item in layout.HitError.Placements)
                if (item.Enabled) ((HitErrorBar)item.Node).Present(play, reset);
        if (layout.Ceiling.AnyEnabled && changed)
        {
            int amount = (int)Math.Round(play.MaximumAccuracy * 10000);
            // This hint is visual only. Failure remains the health rule's decision.
            bool below = play.Target.Active ? play.Target.Invalid || play.Margin < 0 : play.MaximumAccuracy < .98;
            if (reset || belowTarget != below)
            {
                foreach (var item in layout.Ceiling.Placements)
                    item.Node.SelfModulate = below ? new Color("ffc09e") : Colors.White;
                belowTarget = below;
            }
            if (reset || lastMaximum != amount)
            {
                lastMaximum = amount;
                layout.Ceiling.Text(string.Create(CultureInfo.InvariantCulture, $"MAX  {amount / 100d:F2}%"));
            }
        }
        int end = play.Chart.EndMs;
        if (drawProgress)
        {
            double progress = Math.Clamp(play.DisplayTimeMs / Math.Max(1, end), 0, 1);
            foreach (var item in layout.Progress.Placements)
                if (item.Native) ((ProgressBar)item.Node).SetValueNoSignal(progress);
        }
        if (drawHealth)
        {
            foreach (var item in layout.Health.Placements)
            {
                if (!item.Native) continue;
                item.Pills?.Present(play);
                if (lastHealth == play.Health) continue;
                ((ProgressBar)item.Node).SetValueNoSignal(play.Health);
                if (lastHealth < 0 || (lastHealth < .3) != (play.Health < .3))
                    item.Fill!.BgColor = play.Health < .3 ? LowHealth : Mint;
            }
            lastHealth = play.Health;
        }
        if (!drawClock) return;
        int second = Math.Clamp((int)(play.JudgementTimeMs / 1000), 0, end / 1000);
        if (lastSecond == second) return;
        lastSecond = second;
        layout.Clock.Text(string.Create(CultureInfo.InvariantCulture,
            $"{second / 60}:{second % 60:D2}  /  {end / 60000}:{end / 1000 % 60:D2}"));
    }
}
