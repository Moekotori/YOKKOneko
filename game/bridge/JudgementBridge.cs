using System;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class JudgementBridge : Node
{
    [Signal] public delegate void ContextChangedEventHandler();
    private readonly JudgementSelection selection = new();
    internal JudgementRequest Request => selection.Request;
    private JudgementProfile Active => selection.Active;
    public void SetContext(double chartOd, int bmsRank, int sourceKeys, ModBridge? mods,
        double bpm = 120, int bmsPercent = -1, bool o2Jam = false)
    {
        selection.Context(new(chartOd < 0 ? null : chartOd, bmsRank < -1 ? null : bmsRank, sourceKeys,
            bmsPercent > 0 ? bmsPercent : null, o2Jam),
            mods?.Active, bpm);
        EmitSignal(SignalName.ContextChanged);
    }
    public bool Restore(string json) => selection.Load(json);
    public string SerializePreferences() => selection.Save();
    public string Caption() => selection.Preview.Label;
    public void SetJudgeTails(bool enabled) => selection.SetJudgeTails(enabled);
    public void SetMinesEnabled(bool enabled) => selection.SetMinesEnabled(enabled);
    public void SetNoPause(bool enabled) => selection.NoPause = enabled;
    public void SelectFamily(string family)
    {
        if (Enum.TryParse<JudgeFamily>(family, out var id)) selection.SelectFamily(id);
    }
    public void SelectStyle(string style)
    {
        if (style == "BmsAuto") selection.FollowBmsKeys();
        else if (Enum.TryParse<JudgeStyle>(style, out var id)) selection.SelectStyle(id);
    }
    public void ClearOd() => selection.SetOd(null);
    public bool SetOd(int tenths) => selection.SetOd(tenths);
    public bool SetLevel(int level) => selection.SetLevel(level);
    public Dictionary Selection() => new()
    {
        ["label"] = Caption(), ["automatic"] = selection.Automatic, ["od"] = selection.DisplayOd ?? -1,
        ["family"] = Active.Family.ToString(), ["difficulty"] = Active.DifficultyLabel(),
        ["fixed_timing"] = Active.FixedTiming, ["uses_od"] = Active.UsesOd
    };

    public string Probe(double error)
    {
        var rules = selection.Preview;
        if (error < -rules.EarlyMiss) return rules.EmptyPress(error) ? "MISS" : "—";
        return rules.GradeName(rules.Windows.Rate(error));
    }

    public Dictionary Summary()
    {
        var rules = selection.Preview;
        Array<Dictionary> rows = [];
        for (int i = 0; i < rules.Windows.Count; i++)
        {
            var window = rules.Windows[i];
            var source = rules.BaseWindows[i];
            rows.Add(new()
            {
                ["grade"] = rules.GradeName((Grade)i), ["early"] = source.Early, ["late"] = source.Late,
                ["active_early"] = window.Early, ["active_late"] = window.Late,
                ["breaks"] = rules.BreaksCombo((Grade)i)
            });
        }
        Array<Dictionary> levels = [];
        foreach (int value in JudgementConversion.Levels(Active.Family))
        {
            var option = JudgementConversion.AtLevel(Active.Style, value);
            levels.Add(new() { ["value"] = value, ["label"] = option.DifficultyLabel() });
        }
        return new()
        {
            ["family"] = Active.Family.ToString(), ["style"] = Active.Style.ToString(),
            ["level"] = Active.Level, ["label"] = rules.Label, ["od"] = selection.DisplayOd ?? -1,
            ["automatic"] = selection.Automatic, ["source_od"] = selection.Reference.Od ?? -1,
            ["source_rank"] = selection.Reference.HasBmsRank ? selection.Reference.BmsRank!.Value : -1,
            ["native_rank"] = selection.Reference.HasBmsRank && Active.Family == JudgeFamily.Bms,
            ["auto_keys"] = selection.FollowsBmsKeys,
            ["difficulty"] = Active.DifficultyLabel(), ["rows"] = rows, ["levels"] = levels,
            ["bpm"] = rules.PreviewBpm, ["pills"] = rules.O2Pills, ["o2_grid"] = Active.O2JamGrid,
            ["fixed_timing"] = Active.FixedTiming, ["tail_toggle"] = Active.SupportsTailToggle,
            ["judge_tails"] = Active.JudgeTails, ["mines_enabled"] = selection.MinesEnabled,
            ["mine_toggle"] = Active.SupportsMines, ["no_pause"] = selection.NoPause,
            ["tail_early"] = rules.Release.Early,
            ["tail_late"] = rules.Release.Late, ["timed"] = rules.TimedRelease,
            ["grace"] = rules.HoldGraceMs, ["nr"] = rules.NoRelease,
            ["miss"] = rules.GradeName(Grade.Miss), ["timeout"] = rules.LateTimeout,
            ["early_miss"] = rules.EarlyMiss, ["adjusted"] = rules.Windows != rules.BaseWindows
        };
    }

    internal static int[] ScoreDetails(Judgement judge) => judge.Result.BaseScore(judge.Total) is { } points
        ? [points.Earned, points.Maximum, judge.Result.ComboTicks] : [];

    internal static Array<Dictionary> Breakdown(Judgement judge)
    {
        Array<Dictionary> rows = [];
        var rules = judge.Rules;
        for (int i = 0; i <= (int)Grade.Miss; i++)
        {
            var name = rules.GradeName((Grade)i);
            if (name.Length == 0) continue;
            Dictionary row = new() { ["grade"] = name, ["count"] = judge.Result.Hits((Grade)i), ["slot"] = i };
            // Only key heads have a fixed window here. O2Jam evaluates each BPM change.
            if (i < rules.Windows.Count && rules.Family != JudgeFamily.O2Jam)
            {
                row["early"] = rules.Windows[i].Early;
                row["late"] = rules.Windows[i].Late;
            }
            rows.Add(row);
        }
        // Penalties are shown separately. They aren't additional note judgements.
        void Extra(string name, int count)
        {
            if (count > 0) rows.Add(new() { ["grade"] = name, ["count"] = count, ["extra"] = true });
        }
        Extra("MISS", judge.Result.EmptyPresses);
        Extra("HELD", judge.Result.Held);
        Extra("DROP", judge.Result.HoldDrops);
        Extra("MINE", judge.Result.MineHits);
        return rows;
    }

    // Only built for the completed replay. Both accuracy scales use the same
    // six counts, with the file and the local judgement kept separate.
    internal static Dictionary ReplayComparison(Judgement judge, Result? recorded)
    {
        if (recorded is not { } source || judge.Rules.Family != JudgeFamily.Osu) return new();
        Array<Dictionary> rows = [];
        var actual = judge.Result;
        void Add(string label, double original, double computed, bool percent = false) => rows.Add(new()
        {
            ["label"] = label, ["recorded"] = original, ["computed"] = computed, ["percent"] = percent
        });
        bool legacy = source.Style == JudgeStyle.OsuStable;
        Add(legacy ? "stable ACC" : "hud.accuracy", source.Accuracy, actual.Accuracy, true);
        if (legacy) Add("lazer ACC", source.LazerAccuracy, actual.LazerAccuracy, true);
        Add("replays.max_combo", source.MaxCombo, actual.MaxCombo);
        foreach (var grade in Enum.GetValues<Grade>())
            Add(judge.Rules.GradeName(grade), source.Hits(grade), actual.Hits(grade));
        return new() { ["legacy"] = legacy, ["metrics"] = rows };
    }
}
