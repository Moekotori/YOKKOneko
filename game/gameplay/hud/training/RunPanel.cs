using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class RunPanel : TrainingPanel
{
    private static readonly double[] Example = [.927, .945, .94, .958, .973];
    private readonly float[] history = new float[5];
    private string elapsed = "", count = "", best = "", reach = "", combo = "";
    private int length, second, attempts, progress, peak;
    private double? accuracy;

    protected override bool Refresh(PlayFrame? frame, int keys, bool reset)
    {
        var data = frame?.Practice ?? new PracticeStats(12, 876000, 1, 713, .973, 8);
        int s = (int)(data.PlayedMs / 1000);
        int p = (int)Math.Floor(data.Furthest * 1000);
        if (reset || frame is { Finished: true })
        {
            ReadOnlySpan<double> trend = frame == null ? Example : frame.Trend.Span;
            length = trend.Length;
            double min = 1, max = 0;
            foreach (double value in trend) { min = Math.Min(min, value); max = Math.Max(max, value); }
            for (int i = 0; i < length; i++)
                history[i] = 24 - (float)((trend[i] - min) / Math.Max(.005, max - min)) * 20;
        }
        if (!reset && s == second && attempts == data.Attempts && progress == p &&
            peak == data.BestCombo && accuracy == data.BestAccuracy) return false;
        if (reset || s != second) elapsed = $"{s / 60}:{s % 60:00}";
        if (reset || p != progress) reach = (p / 10d).ToString("F1", Culture) + "%";
        if (reset || peak != data.BestCombo) combo = data.BestCombo.ToString(Culture) + "×";
        if (reset || attempts != data.Attempts) count = "#" + data.Attempts.ToString(Culture);
        if (reset || accuracy != data.BestAccuracy)
            best = data.BestAccuracy is double score ? Percent(score) : "—";
        (second, attempts, progress, peak, accuracy) = (s, data.Attempts, p, data.BestCombo, data.BestAccuracy);
        return true;
    }

    public override void _Draw()
    {
        Legend("hud.run", 12, 25, 145, Soft);
        Text(count, 166, 27, 90, 24, Accent);
        Text(elapsed, 240, 28, 152, 28, Paper, HorizontalAlignment.Right);
        Legend("hud.best", 12, 56, 130, Soft);
        Legend("hud.furthest", 160, 56, 125, Soft);
        Text("COMBO", 286, 56, 105, 16, Soft, HorizontalAlignment.Right);
        Text(best, 12, 86, 135, 24, Paper);
        Text(reach, 160, 86, 116, 24, Paper);
        Text(combo, 277, 86, 115, 24, Paper, HorizontalAlignment.Right);
        Legend("hud.last_five", 12, 122, 147, Soft);
        DrawLine(new(165, 114), new(384, 114), Rail, 2);
        for (int i = 0; i < length; i++)
        {
            var point = new Vector2(165 + i * 54, 100 + history[i]);
            if (i > 0) DrawLine(new(point.X - 54, 100 + history[i - 1]), point, Accent, 2, true);
            DrawCircle(point, 4, Accent);
        }
    }
}
