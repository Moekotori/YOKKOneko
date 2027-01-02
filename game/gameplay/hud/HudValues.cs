using System;
using System.Globalization;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

internal enum HudValue
{
    Title, Artist, Creator, DifficultyName, Player, Keys, Stars, BPM, Rate, Score, Accuracy, Ceiling, Combo,
    MaxCombo, Miss, PP, UR, CPS, Time, Remaining, Duration, Progress, Health, Perfect, Great, Good, Ok, Meh, Judgement,
    Source, RankedStatus, CircleSize, OD, HPDrain, ApproachRate, MaxPP,
    TargetAcc, Margin, PeakKPS, LeftKPS, RightKPS, CenterKPS, RecentUR, MeanMs, TailMs, Attempts, RunTime, Retries
}

internal readonly record struct HudTrack(string Title, string Artist, string Creator, string Version, string Player,
    string Source, string RankedStatus, double CS, double AR);

// Integer display units are the dirty keys for both built-in counters and text.
// Static metadata is rebound once on layout/song changes. A null frame is the editor.
internal readonly record struct HudValues(HudTrack Track, PlayFrame? Frame, int Keys, int PP, int CPS, int MaxPP = -1)
{
    public int Read(HudValue field)
    {
        if (field == HudValue.Keys) return Keys;
        if (field == HudValue.PP) return PP;
        if (field == HudValue.MaxPP) return MaxPP;
        if (field == HudValue.CircleSize) return (int)Math.Round((Track.CS > 0 ? Track.CS : Keys) * 100);
        if (field == HudValue.ApproachRate) return (int)Math.Round(Track.AR * 100);
        if (field == HudValue.CPS) return CPS;
        if (Frame is not { } play) return field switch
        {
            HudValue.OD => 850, HudValue.HPDrain => 600,
            HudValue.Stars => 574, HudValue.BPM => 1740, HudValue.Rate => 100, HudValue.Score => 756320,
            HudValue.Accuracy => 9865, HudValue.Ceiling => 9927, HudValue.Combo => 128, HudValue.MaxCombo => 186,
            HudValue.Miss => 2, HudValue.UR => 824, HudValue.Time => 84, HudValue.Remaining => 72,
            HudValue.TargetAcc => 9800, HudValue.Margin => 127, HudValue.PeakKPS => 46,
            HudValue.LeftKPS => 14, HudValue.RightKPS => 16, HudValue.CenterKPS => 4,
            HudValue.RecentUR => 782, HudValue.MeanMs => -43, HudValue.TailMs => 73,
            HudValue.Attempts => 12, HudValue.RunTime => 876, HudValue.Retries => 8,
            HudValue.Duration => 156, HudValue.Progress => 538, HudValue.Health => 83, HudValue.Perfect => 293,
            HudValue.Great => 24, HudValue.Good => 3, HudValue.Ok => 1, _ => 0
        };
        int end = play.Chart.EndMs;
        return field switch
        {
            HudValue.Stars => (int)Math.Round(play.Stars * 100),
            HudValue.OD => (int)Math.Round(play.Chart.OverallDifficulty * 100),
            HudValue.HPDrain => (int)Math.Round(play.Chart.DrainRate * 100),
            HudValue.BPM => play.Chart.Timing.PeriodAt(play.JudgementTimeMs) is > 0 and var ms
                ? (int)Math.Round(600000 * play.Rate / ms) : 0,
            HudValue.Rate => (int)Math.Round(play.Rate * 100),
            HudValue.Score => play.DisplayScore.GetHashCode(),
            HudValue.Accuracy => (int)Math.Round(play.Result.Accuracy * 10000),
            HudValue.Ceiling => (int)Math.Round(play.MaximumAccuracy * 10000),
            HudValue.TargetAcc => play.Target.Active ? (int)Math.Round(play.Target.Accuracy * 10000) : int.MinValue,
            HudValue.Margin => play.Target.Active && !play.Target.Invalid ? (int)Math.Round(play.Margin * 10000) : int.MinValue,
            HudValue.PeakKPS => play.Keys.Load.Peak,
            HudValue.LeftKPS => play.Keys.Load.Left,
            HudValue.RightKPS => play.Keys.Load.Right,
            HudValue.CenterKPS => play.Keys.Load.Middle,
            HudValue.RecentUR => play.Window.All.Count < 2 ? int.MinValue : (int)Math.Round(play.Window.All.UnstableRate * 10),
            HudValue.MeanMs => play.Window.All.Count == 0 ? int.MinValue : (int)Math.Round(play.Window.All.MeanMs * 10),
            HudValue.TailMs => play.Window.Tails.Count == 0 ? int.MinValue : (int)Math.Round(play.Window.Tails.MeanMs * 10),
            HudValue.Attempts => play.HasRecordedInput ? int.MinValue : play.Practice.Attempts,
            HudValue.RunTime => play.HasRecordedInput ? int.MinValue : (int)(play.Practice.PlayedMs / 1000),
            HudValue.Retries => play.HasRecordedInput ? int.MinValue : play.Practice.Retries,
            HudValue.Combo => play.Result.Combo,
            HudValue.MaxCombo => play.Result.MaxCombo,
            HudValue.Miss => play.Result.Miss,
            HudValue.UR => (int)Math.Round(play.UnstableRate * 10),
            HudValue.Time => Math.Clamp((int)(play.JudgementTimeMs / 1000), 0, end / 1000),
            HudValue.Remaining => (int)Math.Ceiling(Math.Max(0, end - Math.Max(0, play.JudgementTimeMs)) / (1000 * play.Rate)),
            HudValue.Duration => end / 1000,
            HudValue.Progress => (int)Math.Floor(Math.Clamp(play.DisplayTimeMs / Math.Max(1, end), 0, 1) * 1000),
            HudValue.Health => (int)Math.Round(play.Health * 100),
            HudValue.Perfect => play.Result.Perfect,
            HudValue.Great => play.Result.Great,
            HudValue.Good => play.Result.Good,
            HudValue.Ok => play.Result.Ok,
            HudValue.Meh => play.Result.Meh,
            HudValue.Judgement => play.LastName.GetHashCode(StringComparison.Ordinal),
            _ => 0
        };
    }

    public string Format(HudValue field, int value)
    {
        var culture = CultureInfo.InvariantCulture;
        if (value == int.MinValue && field >= HudValue.TargetAcc) return "—";
        return field switch
        {
            HudValue.Title => Track.Title,
            HudValue.Artist => Track.Artist,
            HudValue.Source => Track.Source,
            HudValue.RankedStatus => Track.RankedStatus,
            HudValue.ApproachRate when value < 0 => "—",
            HudValue.CircleSize or HudValue.ApproachRate or HudValue.OD or HudValue.HPDrain =>
                (value / 100d).ToString("0.##", culture),
            HudValue.Creator => Track.Creator,
            HudValue.DifficultyName => Track.Version,
            HudValue.Player => Track.Player,
            HudValue.Judgement => Frame?.LastName ?? "MAX",
            HudValue.Stars or HudValue.Rate => (value / 100d).ToString("F2", culture),
            HudValue.BPM => (value / 10d).ToString("0.#", culture),
            HudValue.Accuracy or HudValue.Ceiling or HudValue.TargetAcc => string.Create(culture, $"{value / 100d:F2}%"),
            HudValue.Margin => (value / 100d).ToString("+0.00;-0.00;0.00", culture),
            HudValue.MeanMs or HudValue.TailMs => (value / 10d).ToString("+0.0;-0.0;0.0", culture),
            HudValue.Health => string.Create(culture, $"{value}%"),
            HudValue.Progress => string.Create(culture, $"{value / 10d:F1}%"),
            HudValue.UR or HudValue.RecentUR => (value / 10d).ToString("F1", culture),
            HudValue.Time or HudValue.RunTime or HudValue.Remaining or HudValue.Duration => string.Create(culture, $"{value / 60}:{value % 60:D2}"),
            HudValue.PP or HudValue.MaxPP when value < 0 => "…",
            HudValue.Score => (Frame?.DisplayScore ?? value).ToString("D7", culture),
            _ => value.ToString(culture)
        };
    }
}
