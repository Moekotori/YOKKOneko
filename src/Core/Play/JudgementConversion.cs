using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public readonly record struct JudgementSource(double? Od, int? BmsRank = null, int Keys = 0, int? BmsPercent = null, bool IsO2Jam = false)
{
    public static JudgementSource From(ChartMetadata metadata, double? od = null) =>
        new(od ?? metadata.Osu?.OverallDifficulty, metadata.Format == ChartFormat.Bms ? metadata.BmsRank ?? -1 : null,
            metadata.Keys ?? 0, metadata.BmsDifficulty?.WindowPercent, metadata.Format == ChartFormat.O2Jam);

    // A missing RANK (-1) still identifies a BMS. Nine-button PMS shares the importer only.
    public bool UsesBmsDefaults => BmsRank.HasValue && Keys != 9;
    public bool HasBmsRank => Od == null && BmsRank is >= 0 and <= 4;
    public JudgeStyle BmsStyle => Keys is 5 or 10 ? JudgeStyle.Bms5 : JudgeStyle.Bms7;
    public JudgementSource Effective(ManiaModSet? mods)
    {
        double value = Od ?? double.NaN;
        value = mods?.EffectiveOverallDifficulty(value) ?? value;
        return this with { Od = double.IsFinite(value) ? Math.Clamp(value, 0, 10) : null };
    }
}

// A chart's OD is a timing setting. Stars, LV and note density cannot substitute for it.
// Compare two windows so e.g. a narrow PGREAT alone cannot decide an entire BMS rank.
public static class JudgementConversion
{
    public static ReadOnlySpan<int> Widths => [75, 90, 100, 110, 125];

    // Discrete native levels. osu!mania uses the existing OD control in tenths.
    public static ReadOnlySpan<int> Levels(JudgeFamily family) => family switch
    {
        JudgeFamily.StepMania => [1, 2, 3, 4, 5, 6, 7, 8, 9],
        JudgeFamily.Etterna => [4, 5, 6, 7, 8, 9],
        JudgeFamily.Malody or JudgeFamily.Bms => [0, 1, 2, 3, 4],
        JudgeFamily.Neko or JudgeFamily.Quaver => Widths,
        _ => []
    };

    // New selections and simulations opt in. Recorded profiles keep their own targeting.
    private static JudgementProfile Selection(JudgeStyle style)
    {
        var preset = JudgementProfile.Preset(style);
        return preset with
        {
            PreferPerfectHead = preset.SupportsPerfectHeadPriority,
            IndependentHeadLock = preset.SupportsIndependentHeadLock
        };
    }

    public static JudgementProfile AtLevel(JudgeStyle style, int level)
    {
        var preset = Selection(style);
        if (!Levels(preset.Family).Contains(level)) throw new ArgumentOutOfRangeException(nameof(level));
        return preset.Family is JudgeFamily.Neko or JudgeFamily.Quaver
            ? WithWidth(preset, level) : preset with { Level = level };
    }

    public static JudgementProfile WithWidth(JudgementProfile profile, int percent)
    {
        if (!profile.UsesOd) return profile;
        var standard = profile with { Custom = null };
        return percent == 100 ? standard : standard with
        {
            Custom = new JudgementRules(standard).BaseWindows.Scale(percent / 100d)
        };
    }

    public static int Width(JudgementProfile profile)
    {
        if (profile.Custom is not { } custom) return 100;
        if (profile.Family is not (JudgeFamily.Neko or JudgeFamily.Quaver)) return 0;
        var standard = new JudgementRules(profile with { Custom = null }).BaseWindows;
        int value = (int)Math.Round(custom.Perfect.Early * 100 / standard.Perfect.Early);
        return custom == standard.Scale(value / 100d) ? value : 0;
    }

    public static JudgementProfile Match(JudgeStyle style, JudgementSource reference)
    {
        var preset = Selection(style);
        if (reference.IsO2Jam && preset.Family == JudgeFamily.O2Jam) return preset with { O2JamGrid = true };
        if (!preset.UsesOd) return preset;
        HitWindows source;
        if (reference.HasBmsRank)
        {
            int level = reference.BmsRank!.Value;
            var native = new JudgementProfile(reference.BmsStyle, level)
            {
                BmsPercent = reference.BmsPercent == (level + 1) * 25 ? null : reference.BmsPercent
            };
            if (preset.Family == JudgeFamily.Bms) return native with { Style = style };
            source = new JudgementRules(native).BaseWindows;
        }
        else if (reference.Od is double od && double.IsFinite(od) && preset.Family != JudgeFamily.Osu)
            source = new JudgementRules(JudgementProfile.Preset(JudgeStyle.OsuStable), od).BaseWindows;
        else return preset;

        // Compare unmodified chart-time windows. Apply speed / HR / EZ only once,
        // after selecting the target. Lower loss means a closer relative fit.
        double first = source.Great.Early, second = source.Good.Early;
        double best = double.PositiveInfinity;
        var result = preset;
        foreach (var candidate in Candidates.ByStyle[(int)style])
        {
            double a = candidate.First / first - 1, b = candidate.Second / second - 1;
            double loss = a * a + b * b;
            if (loss >= best) continue;
            best = loss;
            result = candidate.Profile;
        }
        return result;
    }

    private readonly record struct Candidate(JudgementProfile Profile, double First, double Second);

    private static class Candidates
    {
        internal static readonly Candidate[][] ByStyle = Enum.GetValues<JudgeStyle>().Select(Build).ToArray();

        private static Candidate[] Build(JudgeStyle style)
        {
            var profile = JudgementProfile.Preset(style);
            if (!profile.UsesOd) return [];
            var levels = Levels(profile.Family);
            int first = profile.Family is JudgeFamily.Neko or JudgeFamily.Malody ? 0 : 1;
            var choices = new List<Candidate>();
            int count = profile.Family == JudgeFamily.Osu ? 101 : levels.Length;
            for (int i = 0; i < count; i++)
            {
                var next = profile.Family == JudgeFamily.Osu ? profile with { Level = i } : AtLevel(style, levels[i]);
                var windows = new JudgementRules(next).BaseWindows;
                choices.Add(new(next, windows[first].Early, windows[first + 1].Early));
            }
            return choices.ToArray();
        }
    }
}
