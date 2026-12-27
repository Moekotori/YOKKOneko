using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public readonly record struct JudgementSource(double? Od, int? BmsRank = null, int Keys = 0)
{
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
        var preset = JudgementProfile.Preset(style);
        if (!preset.UsesOd) return preset;
        HitWindows source;
        if (reference.HasBmsRank)
        {
            var native = new JudgementProfile(reference.BmsStyle, reference.BmsRank!.Value);
            if (native.Style == style) return native;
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
            bool width = profile.Family is JudgeFamily.Neko or JudgeFamily.Quaver;
            int first = profile.Family is JudgeFamily.Neko or JudgeFamily.Malody ? 0 : 1;
            var choices = new List<Candidate>();
            int min = profile.Family == JudgeFamily.Etterna ? 4 : 0;
            int count = profile.Family switch { JudgeFamily.Osu => 101, JudgeFamily.Etterna => 6,
                _ => width ? Widths.Length : 5 };
            for (int i = 0; i < count; i++)
            {
                var next = width ? WithWidth(profile, Widths[i]) : profile with { Level = min + i };
                var windows = new JudgementRules(next).BaseWindows;
                choices.Add(new(next, windows[first].Early, windows[first + 1].Early));
            }
            return choices.ToArray();
        }
    }
}
