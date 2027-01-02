using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Format once per displayed value, then publish the same string to every
// placement. Extra statistics (including timed difficulty) are opt-in.
internal sealed class HudMetrics(HudLayout layout) : IDisposable
{
    private sealed class Counter(HudWidget widget, HudValue value, string prefix = "", string suffix = "")
    {
        private int last;
        private bool draw;

        public void Show(bool enabled) => draw = widget.Show(enabled);

        public void Present(in HudValues data, bool reset)
        {
            if (!draw) return;
            int current = data.Read(value);
            if (!reset && last == current) return;
            last = current;
            widget.Text(prefix + data.Format(value, current) + suffix);
        }
    }

    private readonly Counter[] counters =
    [
        new(layout["Bpm"], HudValue.BPM, "BPM  "),
        new(layout["Rate"], HudValue.Rate, "×"),
        new(layout["MaxCombo"], HudValue.MaxCombo, "MAX COMBO  "),
        new(layout["Misses"], HudValue.Miss, "MISS  "),
        new(layout["Remaining"], HudValue.Remaining, "−"),
        new(layout["Percent"], HudValue.Progress),
        new(layout["PP"], HudValue.PP, suffix: " pp"),
        new(layout["UR"], HudValue.UR, suffix: " UR"),
        new(layout["CPS"], HudValue.CPS, suffix: " CPS")
    ];
    private readonly LivePerformance performance = new();
    private bool wantsPP, wantsCps, active;
    public HudTrack Track { get; set; }

    public void Show(bool enabled)
    {
        foreach (var counter in counters) counter.Show(enabled);
        layout.Text.Show(enabled);
        layout.Flow.Show(enabled);
        foreach (var widget in layout.Training) widget.Show(enabled);
        foreach (var item in layout.Image.Placements)
            item.Node.Visible = enabled && item.Enabled && ((HudImage)item.Node).HasContent;
        wantsPP = layout["PP"].AnyEnabled;
        wantsCps = layout["CPS"].AnyEnabled;
        foreach (var item in layout.Text.Placements)
        {
            if (!item.Enabled) continue;
            var text = (HudText)item.Node;
            wantsPP |= text.WantsPP;
            wantsCps |= text.WantsCps;
        }
        if (!wantsPP) performance.Dispose();
        active = enabled;
    }

    public void Sample(int keys)
    {
        var data = new HudValues(Track, null, keys, 286, 14, 389);
        Update(data, true);
    }

    public void Present(PlayFrame frame, bool reset)
    {
        if (!active) return;
        if (wantsPP && reset) performance.Prepare(frame.Chart, frame.Mods);
        var data = new HudValues(Track, frame, frame.Chart.Keys, wantsPP ? performance.Read(frame) : 0,
            wantsCps ? frame.Keys.ClicksPerSecond() : 0, performance.Maximum);
        Update(data, reset);
        if (layout.Flow.AnyEnabled)
            foreach (var item in layout.Flow.Placements)
                if (item.Enabled) ((KeyFlow)item.Node).Present(frame);
    }

    private void Update(in HudValues data, bool reset)
    {
        foreach (var widget in layout.Training)
        {
            if (!widget.AnyEnabled) continue;
            if (widget.Kind == "Run")
            {
                bool manual = data.Frame is not { HasRecordedInput: true };
                if (reset) widget.Show(manual);
                if (!manual) continue;
            }
            foreach (var item in widget.Placements)
            {
                if (!item.Enabled) continue;
                if (reset && item.Node is DanMeter dan) dan.SetVersion(Track.Version);
                ((TrainingPanel)item.Node).Present(data.Frame, data.Keys, reset);
            }
        }
        foreach (var counter in counters) counter.Present(data, reset);
        if (layout.Text.AnyEnabled)
            foreach (var item in layout.Text.Placements)
                if (item.Enabled) ((HudText)item.Node).Present(data, reset);
    }

    public void Dispose() => performance.Dispose();
}
