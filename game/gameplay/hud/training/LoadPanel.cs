using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class LoadPanel : TrainingPanel
{
    private readonly LaneLoad[] loads = new LaneLoad[PlayChart.MaxLanes];
    private readonly string[] readings = new string[PlayChart.MaxLanes], peaks = new string[PlayChart.MaxLanes];
    private string split = "", total = "";
    private int count, max, down, high;

    protected override bool Refresh(PlayFrame? frame, int keys, bool reset)
    {
        var load = frame?.Keys.Load;
        bool dirty = reset || count != keys || down != (frame?.Keys.DownMask ?? 5);
        count = keys;
        down = frame?.Keys.DownMask ?? 5;
        int left = 0, middle = 0, right = 0;
        max = 8;
        for (int i = 0; i < keys; i++)
        {
            var next = load != null ? load.Lane(i) : new LaneLoad(3 + (i * 7 + 2) % 5, 8 + i % 3, 157);
            max = Math.Max(max, next.Peak);
            if (load == null)
            {
                if (i < keys / 2) left += next.Kps;
                else if (i >= (keys + 1) / 2) right += next.Kps;
                else middle += next.Kps;
            }
            if (!reset && loads[i] == next) continue;
            dirty = true;
            loads[i] = next;
            readings[i] = next.Kps.ToString(Culture);
            peaks[i] = next.Peak.ToString(Culture);
        }
        int nextHigh = load?.Peak ?? 46;
        if (!dirty && high == nextHigh) return false;
        high = nextHigh;
        if (load != null) (left, middle, right) = (load.Left, load.Middle, load.Right);
        split = keys % 2 == 0 ? $"L  {left}     R  {right}" : $"L  {left}     C  {middle}     R  {right}";
        total = $"{left + middle + right} KPS    ↑ {high}";
        return true;
    }

    public override void _Draw()
    {
        Text(split, 12, 24, 212, 19, Accent);
        Text(total, 224, 24, 204, 19, Paper, HorizontalAlignment.Right, true);
        float step = 347f / Math.Max(1, count);
        Text("KPS", 12, 86, 70, 15, Soft);
        Legend("hud.peak", 12, 112, 70, Soft);
        for (int i = 0; i < count; i++)
        {
            float x = 81 + step * i, h = 30f * loads[i].Kps / max;
            var ink = (down & (1 << i)) != 0 ? Accent : Paper;
            DrawRect(new Rect2(x + 3, 35, step - 6, 30), Rail);
            if (h > 0) DrawRect(new Rect2(x + 3, 65 - h, step - 6, h), ink);
            float y = 65 - 30f * loads[i].Peak / max;
            if (loads[i].Peak > 0) DrawLine(new(x + 3, y), new(x + step - 3, y), Accent, 2);
            int px = count <= 10 ? 20 : 14;
            Text(readings[i], x, 86, step, px, ink, HorizontalAlignment.Center);
            Text(peaks[i], x, 112, step, Math.Min(16, px), Soft, HorizontalAlignment.Center);
        }
    }
}
