using System.Text.Json.Serialization;

namespace YokkoNeko.Core.Play;

// A profile is a value snapshot. No arrays owned by the settings editor enter a round.
public enum JudgeStyle { Neko, Bms7, Bms5, OsuStable, OsuLazer, MalodyPc, MalodyV, MalodyPro, Etterna, Quaver, Ez2Ac,
    O2Jam, O2JamEasy, O2JamHard, OsuScoreV2, StepMania }
public enum JudgeFamily { Neko, Bms, Osu, Malody, Etterna, Quaver, Ez2Ac, O2Jam, StepMania }

[method: JsonConstructor]
public readonly record struct HitWindow(double Early, double Late)
{
    public HitWindow(double ms) : this(ms, ms) { }
    public bool Includes(double error) => error >= -Early && error <= Late;
    public double Side(double error) => error < 0 ? Early : Late;
    internal HitWindow Scale(double scale) => new(Early * scale, Late * scale);
}

// Positive distances from the note, in milliseconds. Unused grades have zero width.
// stable only awards 50 on the early side.
public readonly record struct HitWindows(HitWindow Perfect, HitWindow Great, HitWindow Good,
    HitWindow Ok = default, HitWindow Meh = default)
{
    public HitWindow this[int index] => index switch
    {
        0 => Perfect, 1 => Great, 2 => Good, 3 => Ok, 4 => Meh,
        _ => throw new ArgumentOutOfRangeException(nameof(index), "issue.judge.window")
    };

    [JsonIgnore] public int Count => Meh.Early > 0 ? 5 : Ok.Early > 0 ? 4 : 3;
    [JsonIgnore] public double Early => this[Count - 1].Early;
    [JsonIgnore] public double Late => Meh.Late > 0 ? Meh.Late : Ok.Late > 0 ? Ok.Late : Good.Late;

    public Grade Rate(double error) => RateAt(error, 0);

    // Compare in the same time domain as the expiry queue. Subtracting the note
    // from an absolute timestamp first can turn an exact fractional boundary into a miss.
    public Grade RateAt(double time, int target)
    {
        for (int i = 0; i < Count; i++)
        {
            var w = this[i];
            if (time >= target - w.Early && time <= target + w.Late) return (Grade)i;
        }
        return Grade.Miss;
    }

    public HitWindows With(int index, HitWindow window) => index switch
    {
        0 => this with { Perfect = window }, 1 => this with { Great = window },
        2 => this with { Good = window }, 3 => this with { Ok = window },
        4 => this with { Meh = window }, _ => throw new ArgumentOutOfRangeException(nameof(index), "issue.judge.window")
    };

    public HitWindows Scale(double scale) => new(Perfect.Scale(scale), Great.Scale(scale),
        Good.Scale(scale), Ok.Scale(scale), Meh.Scale(scale));

    internal bool Valid(JudgeStyle style, int count)
    {
        HitWindow previous = default;
        for (int i = 0; i < 5; i++)
        {
            var w = this[i];
            if (i >= count)
            {
                if (w != default) return false;
                continue;
            }
            if (!(w.Early > previous.Early && w.Early <= 500)) return false;
            if (i == 4 && style is JudgeStyle.OsuStable or JudgeStyle.OsuScoreV2)
            {
                if (w.Late != 0) return false;
            }
            else if (!(w.Late > previous.Late && w.Late <= 500)) return false;
            previous = w;
        }
        return true;
    }
}

// Osu levels use tenths of OD, -1 follows the chart. Other styles use their native level numbers.
public sealed record JudgementProfile(JudgeStyle Style = JudgeStyle.Neko, int Level = 0,
    HitWindows? Custom = null, int ReleasePercent = 100)
{
    public static JudgementProfile Default { get; } = new();
    // Old replay headers omit both options and retain the native rules.
    public bool JudgeTails { get; init; } = Style != JudgeStyle.Ez2Ac;
    [JsonIgnore] public bool SupportsTailToggle => Style != JudgeStyle.Ez2Ac;
    [JsonIgnore] public bool FixedTiming => Style == JudgeStyle.Ez2Ac;
    [JsonIgnore] public bool UsesOd => !FixedTiming && Family != JudgeFamily.O2Jam;
    [JsonIgnore] public bool SupportsMines => Family is JudgeFamily.Bms or JudgeFamily.Etterna
        or JudgeFamily.StepMania or JudgeFamily.Quaver;
    public bool MinesEnabled { get; init; } = true;
    // Older recordings keep their press-BPM release windows.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool O2JamGrid { get; init; }
    // Missing in older recordings, which always targeted the first pending head.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PreferPerfectHead { get; init; }
    internal bool SupportsPerfectHeadPriority => Family is JudgeFamily.Neko or JudgeFamily.O2Jam or JudgeFamily.Malody or JudgeFamily.Quaver;
    // Keep the original lock behaviour when playing back pre-fix recordings.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IndependentHeadLock { get; init; }
    internal bool SupportsIndependentHeadLock => Style is JudgeStyle.OsuStable or JudgeStyle.OsuScoreV2
        or JudgeStyle.Quaver or JudgeStyle.Ez2Ac;
    // Exact beatoraja window percentage, when the chart uses a non-preset rank.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BmsPercent { get; init; }

    public JudgementProfile ForChart(bool hasMines) =>
        MinesEnabled || hasMines ? this : this with { MinesEnabled = true };

    public static JudgementProfile Preset(JudgeStyle style) => new(style, FamilyOf(style) switch
    {
        JudgeFamily.Bms or JudgeFamily.Malody => 2,
        JudgeFamily.Osu => -1,
        JudgeFamily.Etterna or JudgeFamily.StepMania => 4,
        _ => 0
    });

    public static JudgeFamily FamilyOf(JudgeStyle style) => style switch
    {
        JudgeStyle.Bms7 or JudgeStyle.Bms5 => JudgeFamily.Bms,
        JudgeStyle.OsuStable or JudgeStyle.OsuScoreV2 or JudgeStyle.OsuLazer => JudgeFamily.Osu,
        JudgeStyle.MalodyPc or JudgeStyle.MalodyV or JudgeStyle.MalodyPro => JudgeFamily.Malody,
        JudgeStyle.Etterna => JudgeFamily.Etterna,
        JudgeStyle.StepMania => JudgeFamily.StepMania,
        JudgeStyle.Quaver => JudgeFamily.Quaver,
        JudgeStyle.Ez2Ac => JudgeFamily.Ez2Ac,
        JudgeStyle.O2Jam or JudgeStyle.O2JamEasy or JudgeStyle.O2JamHard => JudgeFamily.O2Jam,
        JudgeStyle.Neko => JudgeFamily.Neko,
        _ => throw new ArgumentOutOfRangeException(nameof(style), "issue.judge.profile")
    };

    [JsonIgnore] public JudgeFamily Family => FamilyOf(Style);
    [JsonIgnore] public bool Edited => Custom.HasValue || ReleasePercent != 100;
    [JsonIgnore] public int GradeCount => Family switch
    {
        JudgeFamily.Bms or JudgeFamily.Ez2Ac => 4,
        JudgeFamily.Osu or JudgeFamily.Etterna or JudgeFamily.StepMania or JudgeFamily.Quaver => 5,
        _ => 3
    };

    public bool IsValid()
    {
        if (!Enum.IsDefined(Style) || O2JamGrid && Family != JudgeFamily.O2Jam ||
            PreferPerfectHead && !SupportsPerfectHeadPriority || IndependentHeadLock && !SupportsIndependentHeadLock ||
            ReleasePercent is < 50 or > 200 ||
            BmsPercent.HasValue && (Style is not (JudgeStyle.Bms7 or JudgeStyle.Bms5) ||
                BmsPercent is < 1 or > BmsTiming.MaxPercent) ||
            Custom is { } custom && !custom.Valid(Style, GradeCount)) return false;
        return Family switch
        {
            JudgeFamily.Bms or JudgeFamily.Malody => Level is >= 0 and <= 4,
            JudgeFamily.Osu => Level is >= -1 and <= 100,
            JudgeFamily.StepMania => Level is >= 1 and <= 9,
            JudgeFamily.Etterna => Level is >= 4 and <= 9,
            JudgeFamily.Ez2Ac or JudgeFamily.O2Jam => Level == 0 && !Edited,
            _ => Level == 0
        };
    }

    public string DifficultyLabel() => Family switch
    {
        JudgeFamily.Bms => BmsPercent is int percent ? $"{percent}%" : $"R{Level}",
        JudgeFamily.Ez2Ac => "FNEX",
        JudgeFamily.O2Jam => "BPM",
        JudgeFamily.Malody => ((char)('A' + Level)).ToString(),
        JudgeFamily.Etterna or JudgeFamily.StepMania => $"J{Level}",
        JudgeFamily.Osu => Level == -1 ? "OD" : FormattableString.Invariant($"OD{Level / 10d:0.#}"),
        _ => JudgementConversion.Width(this) is > 0 and var width ? $"{width}%" : "*"
    };

    public string Label(double? chartOd = null)
    {
        string name = Style switch
        {
            JudgeStyle.Bms7 => $"BMS 7K {DifficultyLabel()}",
            JudgeStyle.Bms5 => $"BMS 5K {DifficultyLabel()}",
            JudgeStyle.OsuStable or JudgeStyle.OsuScoreV2 or JudgeStyle.OsuLazer =>
                (Style switch
                {
                    JudgeStyle.OsuStable => "osu!stable",
                    JudgeStyle.OsuScoreV2 => "osu!ScoreV2",
                    _ => "osu!lazer"
                }) +
                (Level < 0 && chartOd == null ? "" :
                    FormattableString.Invariant($" OD{(Level < 0 ? chartOd : Level / 10d):0.##}")),
            JudgeStyle.MalodyPc => $"Malody PC {(char)('A' + Level)}",
            JudgeStyle.MalodyV => $"Malody V {(char)('A' + Level)}",
            JudgeStyle.MalodyPro => $"Malody V Pro {(char)('A' + Level)}",
            JudgeStyle.Etterna => Level == 9 ? "Etterna Justice" : $"Etterna J{Level}",
            JudgeStyle.StepMania => $"StepMania J{Level}",
            JudgeStyle.Quaver => "Quaver Standard",
            JudgeStyle.Ez2Ac => "EZ2AC FNEX",
            JudgeStyle.O2JamEasy => "O2Jam Easy",
            JudgeStyle.O2Jam => "O2Jam Normal",
            JudgeStyle.O2JamHard => "O2Jam Hard",
            _ => "YOKKO"
        };
        if (Custom.HasValue && Family is JudgeFamily.Neko or JudgeFamily.Quaver &&
            JudgementConversion.Width(this) is > 0 and var width)
            return $"{(Family == JudgeFamily.Quaver ? "Quaver" : name)} {width}%" + (ReleasePercent == 100 ? "" : " *");
        return Edited ? name + " *" : name;
    }
}
