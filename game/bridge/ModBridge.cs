using System.Linq;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Mods;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class ModBridge : Node
{
    private readonly ModSelection selection = new();
    internal ManiaModSet Active => selection.Active;
    internal ManiaModSet ForChart(int index) => selection.ForChart(index);
    internal bool IsNsvFor(int index) => selection.IsNsvFor(index);
    public bool SelectSvChart(int index) => selection.SelectSvChart(index);
    public bool ToggleNsv() => selection.ToggleNsv();
    public bool Restore(string json) => selection.Load(json);
    public string SerializePreferences() => selection.Save();
    public string CapturePreset() => selection.CapturePreset();
    public bool ApplyPreset(string value) => selection.ApplyPreset(value);
    public void ResetMods() => selection.Clear();
    public void SetPlaybackRate(double rate) => selection.SetPlaybackRate(rate);
    public bool SetExactRate(double rate) => selection.SetExactRate(rate);
    public bool SetTargetBpm(double source, double target) => selection.SetTargetBpm(source, target);
    public void ToggleMod(string key) => selection.Toggle(key);
    public void Reroll() => selection.Reroll();
    public void Configure(string key, string option, double value) => selection.Change(key, option, value);

    public Array<Dictionary> Catalog()
    {
        Array<Dictionary> rows = [];
        foreach (var mod in OsuManiaModParityCatalog.NativeMania)
            rows.Add(new()
            {
                ["key"] = mod.Key, ["code"] = mod.Acronym, ["name"] = mod.Name,
                ["conflicts"] = OsuManiaModParityCatalog.RuntimeAll
                    .Where(other => ManiaModCompatibility.Conflicts(mod.Id, other.Id))
                    .Select(other => other.Key).ToArray()
            });
        return rows;
    }

    public Array<Dictionary> Drills()
    {
        Array<Dictionary> rows = [];
        foreach (var mod in OsuManiaModParityCatalog.Drills)
            rows.Add(new() { ["key"] = mod.Key, ["code"] = mod.Acronym });
        return rows;
    }

    public Dictionary Summary()
    {
        var speed = selection.PlaybackRate;
        var current = selection.Current;
        var keys = new Array<string>();
        foreach (var id in current.Mods) keys.Add(OsuManiaModParityCatalog.Get(id).Key);
        return new()
        {
            ["keys"] = keys, ["codes"] = string.Join("  ", current.Acronyms),
            ["details"] = string.Join("  ·  ", current.DisplayLabels), ["rate"] = speed.Value,
            ["rate_min"] = speed.Min, ["rate_max"] = speed.Max, ["rate_step"] = speed.Step,
            ["rate_key"] = Active.PlaybackRateMod is { } rateMod ? OsuManiaModParityCatalog.Get(rateMod).Key : "",
            ["multiplier"] = Active.ScoreMultiplier, ["dynamic"] = Active.HasDynamicRate,
            ["drill"] = Active.Drill is { } drill ? OsuManiaModParityCatalog.Get(drill).Key : "",
            ["fingerprint"] = current.Fingerprint, ["nsv"] = selection.Nsv
        };
    }

    public Array<Dictionary> Options(string key)
    {
        Array<Dictionary> options = [];
        foreach (var o in selection.Options(key))
            options.Add(new() { ["name"] = o.Name, ["value"] = o.Value, ["min"] = o.Min, ["max"] = o.Max, ["step"] = o.Step });
        return options;
    }
}
