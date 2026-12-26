using System;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class JudgementBridge : Node
{
    private readonly JudgementSelection selection = new();
    internal JudgementRequest Request => selection.Request;
    private JudgementProfile Active => selection.Active;
    public void SetContext(double chartOd, int bmsRank, int sourceKeys, ModBridge? mods) =>
        selection.Context(new(chartOd < 0 ? null : chartOd, bmsRank, sourceKeys), mods?.Active);
    public bool Restore(string json) => selection.Load(json);
    public string SerializePreferences() => selection.Save();
    public string Caption() => selection.Preview.Label;
    public void ResetCurrent() => selection.ResetCurrent();
    public void ResetAll() => selection.ResetAll();
    public void SetAutomatic(bool enabled) => selection.SetAutomatic(enabled);
    public int[] Widths() => JudgementConversion.Widths.ToArray();
    public void SelectFamily(string family)
    {
        if (Enum.TryParse<JudgeFamily>(family, out var id)) selection.SelectFamily(id);
    }
    public void SelectStyle(string style)
    {
        if (Enum.TryParse<JudgeStyle>(style, out var id)) selection.SelectStyle(id);
    }
    public bool SetLevel(int level) => selection.SetLevel(level);
    public bool SetOd(int tenths) => selection.SetOd(tenths);
    public Dictionary Selection() => new()
    {
        ["label"] = Caption(), ["automatic"] = selection.Automatic, ["od"] = selection.DisplayOd ?? -1
    };
    public bool SetRelease(int percent) => selection.SetRelease(percent);
    public bool SetWidth(int percent) => selection.SetWidth(percent);
    public bool SetWindow(int index, bool late, double ms, bool linked) =>
        selection.SetWindow(index, late, ms, linked);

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
        return new()
        {
            ["family"] = Active.Family.ToString(), ["style"] = Active.Style.ToString(),
            ["level"] = Active.Level, ["label"] = rules.Label, ["od"] = rules.OverallDifficulty,
            ["width_percent"] = selection.WidthPercent,
            ["automatic"] = selection.Automatic, ["source_od"] = selection.Reference.Od ?? -1,
            ["source_rank"] = selection.Reference.HasBmsRank ? selection.Reference.BmsRank!.Value : -1,
            ["suggestion"] = selection.Suggested.DifficultyLabel(), ["can_reset"] = selection.CanReset,
            ["matched_od"] = selection.MatchedByOd ? selection.DisplayOd!.Value : -1,
            ["edited"] = !selection.Automatic && !selection.MatchedByOd && Active.Edited, ["rows"] = rows,
            ["release"] = Active.ReleasePercent, ["tail_early"] = rules.Release.Early,
            ["tail_late"] = rules.Release.Late, ["timed"] = rules.TimedRelease,
            ["grace"] = rules.HoldGraceMs, ["nr"] = rules.NoRelease,
            ["miss"] = rules.GradeName(Grade.Miss), ["timeout"] = rules.LateTimeout,
            ["early_miss"] = rules.EarlyMiss, ["adjusted"] = rules.Windows != rules.BaseWindows
        };
    }

    internal static Array<Dictionary> Breakdown(Judgement judge)
    {
        Array<Dictionary> rows = [];
        for (int i = 0; i <= (int)Grade.Miss; i++)
        {
            var name = judge.Rules.GradeName((Grade)i);
            if (name.Length != 0) rows.Add(new() { ["grade"] = name, ["count"] = judge.Result.Hits((Grade)i) });
        }
        if (judge.Result.EmptyPresses > 0) rows.Add(new() { ["grade"] = "MISS", ["count"] = judge.Result.EmptyPresses });
        if (judge.Result.HoldDrops > 0) rows.Add(new() { ["grade"] = "DROP", ["count"] = judge.Result.HoldDrops });
        if (judge.Result.MineHits > 0) rows.Add(new() { ["grade"] = "MINE", ["count"] = judge.Result.MineHits });
        return rows;
    }
}
