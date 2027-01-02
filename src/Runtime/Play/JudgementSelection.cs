using System.Collections.Immutable;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public readonly record struct JudgementPreset(JudgeStyle Style, int? PresetOd, bool FollowBmsKeys, int? NativeLevel = null);

// Capture all format preferences before loading. The actual file can differ from the preview.
public readonly record struct JudgementRequest(JudgementPreset Regular, JudgementPreset Bms, bool JudgeTails, bool MinesEnabled,
    JudgementPreset? O2Jam = null, ImmutableDictionary<JudgeFamily, bool>? NoPause = null)
{
    public static bool DefaultNoPause(JudgeFamily family) => family is JudgeFamily.Etterna or JudgeFamily.StepMania;
    public bool NoPauseFor(JudgeFamily family) =>
        NoPause != null && NoPause.TryGetValue(family, out var enabled) ? enabled : DefaultNoPause(family);

    public JudgementProfile Resolve(JudgementSource source, ManiaModSet? mods)
    {
        var (selected, presetOd, followKeys, nativeLevel) = source.IsO2Jam
            ? O2Jam ?? new JudgementPreset(JudgeStyle.O2Jam, null, false)
            : source.UsesBmsDefaults ? Bms : Regular;
        var style = followKeys && source.BmsRank.HasValue ? source.BmsStyle : selected;
        var profile = nativeLevel is int level ? JudgementConversion.AtLevel(style, level)
            : presetOd is int od && JudgementProfile.FamilyOf(style) == JudgeFamily.Osu
                ? JudgementConversion.Match(style, default) with { Level = od }
                : JudgementConversion.Match(style, presetOd is int pinned ? new(pinned / 10d) : source.Effective(mods));
        return profile with { JudgeTails = profile.SupportsTailToggle && JudgeTails, MinesEnabled = MinesEnabled };
    }
}

public sealed class JudgementSelection
{
    private JudgementChoices regular = new();
    private JudgementChoices bms = new() { Selected = JudgeStyle.Bms7 };
    private JudgementChoices o2Jam = new() { Selected = JudgeStyle.O2Jam };
    private JudgementChoices Current => source.IsO2Jam ? o2Jam : source.UsesBmsDefaults ? bms : regular;
    private JudgementSource source;
    private double chartBpm = 120;
    private ManiaModSet mods = ManiaModSet.Empty;
    public bool JudgeTails { get; private set; } = true;
    public bool MinesEnabled { get; private set; } = true;
    private ImmutableDictionary<JudgeFamily, bool> noPause = ImmutableDictionary<JudgeFamily, bool>.Empty;
    public bool NoPause
    {
        get => Request.NoPauseFor(Active.Family);
        set => noPause = noPause.SetItem(Active.Family, value);
    }
    public JudgementRules Preview { get; private set; } = new(JudgementProfile.Preset(JudgeStyle.OsuLazer));
    public JudgementProfile Active => Preview.Profile;
    public JudgementSource Reference => source.Effective(mods);
    public bool Automatic => Current.Preset is { PresetOd: null, NativeLevel: null };
    public double? DisplayOd => !Active.UsesOd || Current.Preset.NativeLevel.HasValue ? null : Active.Family == JudgeFamily.Osu ? Preview.OverallDifficulty
        : Current.Preset.PresetOd / 10d ?? Reference.Od;
    public bool FollowsBmsKeys => Current.Preset.FollowBmsKeys;
    public JudgementRequest Request => new(regular.Preset, bms.Preset, JudgeTails, MinesEnabled, o2Jam.Preset, noPause);

    public void Context(JudgementSource chart, ManiaModSet? current, double bpm = 120)
    {
        if (source == chart && chartBpm == bpm && ReferenceEquals(mods, current ?? ManiaModSet.Empty)) return;
        chartBpm = bpm;
        source = chart;
        mods = current ?? ManiaModSet.Empty;
        Refresh();
    }

    public void SelectFamily(JudgeFamily family)
    {
        if (!Enum.IsDefined(family)) return;
        Current.Selected = Current.Variants[(int)family];
        Refresh();
    }

    public void FollowBmsKeys()
    {
        Current.FollowBmsKeys = true;
        Current.Selected = Current.Variants[(int)JudgeFamily.Bms] = JudgeStyle.Bms7;
        Refresh();
    }

    public void SelectStyle(JudgeStyle style)
    {
        if (!Enum.IsDefined(style)) return;
        if (JudgementProfile.FamilyOf(style) == JudgeFamily.Bms) Current.FollowBmsKeys = false;
        Current.Selected = style;
        Current.Variants[(int)JudgementProfile.FamilyOf(style)] = style;
        Refresh();
    }

    public void SetJudgeTails(bool enabled)
    {
        if (!Active.SupportsTailToggle) return;
        JudgeTails = enabled;
        Refresh();
    }

    public void SetMinesEnabled(bool enabled)
    {
        MinesEnabled = enabled;
        Refresh();
    }

    public bool SetOd(int? tenths)
    {
        if (!Active.UsesOd || tenths is < 0 or > 100) return false;
        Current.NativeLevel[(int)Current.Selected] = null;
        Current.PresetOd[(int)Current.Selected] = tenths;
        Refresh();
        return true;
    }

    public bool SetLevel(int level)
    {
        if (!JudgementConversion.Levels(Active.Family).Contains(level)) return false;
        Current.PresetOd[(int)Current.Selected] = null;
        Current.NativeLevel[(int)Current.Selected] = level;
        Refresh();
        return true;
    }

    private void Refresh() => Preview = new(Request.Resolve(source, mods), source.Od ?? 5, mods, previewBpm: chartBpm);

    public string Save() => new JudgementPreferences(3, regular, bms, JudgeTails, MinesEnabled, o2Jam)
        { NoPause = noPause }.Save();

    public bool Load(string value)
    {
        if (JudgementPreferences.Read(value) is not { } saved) return false;
        regular = saved.Regular;
        bms = saved.Bms;
        o2Jam = saved.O2Jam ?? new() { Selected = JudgeStyle.O2Jam };
        JudgeTails = saved.JudgeTails;
        MinesEnabled = saved.MinesEnabled;
        noPause = saved.EtternaNoPause is bool legacy && !saved.NoPause.ContainsKey(JudgeFamily.Etterna)
            ? saved.NoPause.Add(JudgeFamily.Etterna, legacy) : saved.NoPause;
        Refresh();
        return true;
    }
}
