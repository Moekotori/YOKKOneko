using System;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class DanMeter : TrainingPanel
{
    private Label map = null!, version = null!, badge = null!, sign = null!, grade = null!,
        accuracy = null!, status = null!, margin = null!, misses = null!, time = null!;
    private DanGraph graph = null!;
    private int lastSecond, lastMiss, lastLevel, lastAccuracy, lastCount;
    private bool cleared, failed, seven;
    private double? level;
    private string bound = "";
    private string difficulty = "";
    protected override int IntervalMs => 16;

    public override void _Ready()
    {
        base._Ready();
        map = GetNode<Label>("Map");
        version = GetNode<Label>("Version");
        badge = GetNode<Label>("Badge");
        sign = GetNode<Label>("Sign");
        grade = GetNode<Label>("Performance");
        accuracy = GetNode<Label>("Accuracy");
        status = GetNode<Label>("Status");
        margin = GetNode<Label>("Margin");
        misses = GetNode<Label>("Misses");
        time = GetNode<Label>("Time");
        graph = GetNode<DanGraph>("Graph");
        if (GetParent() is not PlayField) Present(null, 4, true);
    }

    internal void SetVersion(string value) => difficulty = value;

    private void Bind(RoundDan? meter, int keys)
    {
        var estimate = meter?.Map ?? default;
        seven = estimate.Regular != null || keys == 7;
        level = estimate.Numeric;
        string label = (estimate.Reform ?? estimate.Regular ?? "—").ToUpperInvariant().Replace("MID/", "MID-");
        bound = label.StartsWith("<") ? "< " : label.StartsWith(">") ? "> " : "";
        if (bound.Length > 0 && estimate.MixedRoute != null)
            level = bound == "< " ? seven ? -.4 : -2.4 : seven ? 14.4 : 20.4;
        map.Text = bound.Length == 0 && level is double value
            ? DanBadge.Of(DanPerformance.Fifths(value, DanPerformance.Reference, 0, 0), seven).Name : label;
        version.Text = difficulty.Length > 0 ? difficulty : seven ? "7K REGULAR" : $"{keys}K";
        version.OffsetLeft = map.OffsetLeft + Math.Min(map.Size.X, map.GetThemeDefaultFont().GetStringSize(map.Text, fontSize: 12).X) + 12;
        graph.Bind(meter?.Density ?? default);
    }

    protected override bool Refresh(PlayFrame? frame, int keys, bool reset)
    {
        var meter = frame == null ? keys == 7 ? SevenExample : Example : frame.DanMeter;
        if (reset) Bind(meter, keys);
        int duration = Math.Max(1, meter?.EndMs ?? frame?.Chart.EndMs ?? 1);
        double now = Math.Clamp(frame?.JudgementTimeMs ?? 235000, 0, duration);
        graph.Present(now / duration, frame?.MissMarkers ?? ((UInt128.One << 24) | (UInt128.One << 66)));
        int second = (int)Math.Ceiling((duration - now) / 1000);
        if (reset || second != lastSecond)
        {
            lastSecond = second;
            time.Text = string.Create(Culture, $"-{second / 60}:{second % 60:D2}");
        }
        int lost = frame?.Result.Mistakes ?? 2;
        if (reset || lastMiss != lost)
        {
            lastMiss = lost;
            misses.Text = "×" + lost.ToString(Culture);
        }

        int count = frame?.Result.Judged ?? 5000;
        bool failure = frame?.Failed == true;
        if (!reset && count == lastCount && failed == failure) return false;
        bool first = lastCount == 0 && count > 0;
        lastCount = count;
        double acc = frame?.Result.Accuracy ?? .9202;
        int units = (int)Math.Round(acc * 10000);
        bool rated = count > 0 && level.HasValue;
        int current = rated ? DanPerformance.Fifths(level!.Value, acc, count, frame?.TotalObjects ?? count) : int.MinValue;
        if (reset || current != lastLevel)
        {
            lastLevel = current;
            var rank = rated ? DanBadge.Of(current, seven, bound) : new DanBadge("—", "—", "");
            grade.Text = rank.Name;
            badge.Text = rank.Glyph;
            sign.Text = rank.Sign;
        }
        double target = frame?.Target is { Source: TargetSource.Dan } course ? course.Accuracy : DanPerformance.Reference;
        bool invalid = frame?.Target.Invalid == true || target <= 0;
        if (reset || first || units != lastAccuracy || failure != failed || (acc >= target) != cleared)
        {
            lastAccuracy = units;
            failed = failure;
            cleared = acc >= target;
            accuracy.Text = count == 0 ? "—" : Percent(acc);
            status.Text = failed ? "FAIL" : invalid ? "—" : count == 0 ? "READY" : cleared ? "CLEAR" : "PASS";
            status.SelfModulate = failed ? Rose : cleared && count > 0 && !invalid ? Mint : Paper;
            margin.Text = failed || invalid ? "—" : count == 0 ? Percent(target) :
                cleared ? "+" + Percent(acc - target) : (target - acc < .00005 ? "<0.01%" : Percent(target - acc)) + " TO CLEAR";
        }
        return false;
    }

    private static readonly RoundDan Example = MakeExample();
    private static readonly RoundDan SevenExample = Example with { Map = new(null, null, "Azimuth mid") { Numeric = 12 } };

    private static RoundDan MakeExample()
    {
        byte[] density = new byte[176];
        for (int i = 0; i < density.Length; i++)
        {
            int section = i % 46;
            density[i] = (byte)(i > 166 ? 8 : section < 9 ? 42 + 4 * Math.Sin(i) :
                77 + 9 * Math.Sin(i * 2.8) + 7 * Math.Sin(i * .41) + 5 * Math.Sin(i * 1.5));
        }
        return new(new("Theta mid/low", null) { Numeric = 17.8 }, density, 280000);
    }
}
