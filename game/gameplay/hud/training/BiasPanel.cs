using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class BiasPanel : TrainingPanel
{
    private readonly string[] offsets = new string[PlayChart.MaxLanes];
    private readonly float[] errors = new float[PlayChart.MaxLanes];
    private string ur = "", early = "", late = "", tail = "";
    private int keys, samples;
    private float share;
    private bool hasSplit;

    protected override bool Refresh(PlayFrame? frame, int count, bool reset)
    {
        if (!reset && frame != null && samples == frame.TimingCount) return false;
        keys = count;
        samples = frame?.TimingCount ?? 64;
        var window = frame?.Window;
        var all = window?.All;
        ur = all?.Count < 2 ? "—" : (all?.UnstableRate ?? 78.2).ToString("F1", Culture);
        int e = all?.Early ?? 26, l = all?.Late ?? 35;
        hasSplit = e + l > 0;
        share = hasSplit ? e / (float)(e + l) : .5f;
        int pct = (int)Math.Round(100d * share);
        early = hasSplit ? "EARLY " + pct + "%" : "EARLY —";
        late = hasSplit ? (100 - pct) + "% LATE" : "— LATE";
        tail = window?.Tails.Count == 0 ? "—" : Signed(window?.Tails.MeanMs ?? 7.3) + " ms";
        for (int i = 0; i < count; i++)
        {
            var lane = window?.Lane(i);
            float mean = (float)(lane?.MeanMs ?? Math.Sin(i * 1.7 - 1.2) * 11.2);
            errors[i] = mean;
            offsets[i] = lane?.Count == 0 ? "—" : count <= 8 ? Signed(mean) : mean.ToString("+0;-0;0", Culture);
        }
        return true;
    }

    public override void _Draw()
    {
        Legend("hud.recent", 12, 23, 107, Soft);
        Text(ur, 117, 24, 80, 23, Paper);
        Legend("hud.tail", 215, 23, 108, Soft);
        Text(tail, 300, 23, 128, 20, Accent, HorizontalAlignment.Right);
        Text(early, 12, 52, 105, 16, Accent);
        Text(late, 323, 52, 105, 16, Rose, HorizontalAlignment.Right);
        DrawRect(new Rect2(118, 43, 204, 5), hasSplit ? Rose : Rail);
        if (hasSplit) DrawRect(new Rect2(118, 43, 204 * share, 5), Accent);
        DrawLine(new(220, 39), new(220, 52), Paper, 2);
        float step = 416f / Math.Max(keys, 1);
        for (int i = 0; i < keys; i++)
        {
            float x = 12 + i * step;
            float h = Math.Clamp(errors[i] * .75f, -15, 15);
            var ink = h < 0 ? Accent : h > 0 ? Rose : Soft;
            DrawRect(new Rect2(x + 3, 78 - Math.Max(h, 0), step - 6, Math.Abs(h) + 1), ink);
            DrawLine(new(x + 2, 78), new(x + step - 2, 78), Soft, 1);
            Text(offsets[i], x, 114, step, keys <= 8 ? 18 : 12, ink, HorizontalAlignment.Center);
        }
    }
}
