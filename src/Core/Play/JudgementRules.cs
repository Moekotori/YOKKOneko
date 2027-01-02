using System.Globalization;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Resolve exactly once before play. Both preview and input use signed chart-time offsets.
public sealed class JudgementRules
{
    public JudgementProfile Profile { get; }
    public JudgeStyle Style => Profile.Style;
    public JudgeFamily Family => Profile.Family;
    public HitWindows BaseWindows { get; }
    public HitWindows Windows { get; }
    public HitWindows Release { get; }
    public HitWindows ScratchWindows { get; }
    public HitWindows ScratchRelease { get; }
    public double ScratchTimeout { get; }
    public double EarlyMiss { get; }
    public double EarlyReleaseMiss { get; }
    public double LateTimeout { get; }
    public HitWindow Mine { get; }
    internal bool UsesClosestRow => Family is JudgeFamily.Etterna or JudgeFamily.StepMania;
    internal bool ScoresSustains => Family == JudgeFamily.StepMania && Profile.JudgeTails;
    public double HoldGraceMs { get; }
    public double RollMs { get; }
    public double OverallDifficulty { get; }
    public double PreviewBpm { get; }
    public bool O2Pills { get; }
    internal double O2Scale => scale;
    private double TimingBpm(double bpm) => Profile.O2JamGrid && double.IsFinite(bpm) && bpm > 0
        ? Math.Clamp(bpm, 1, 60000) : O2JamState.Bpm(bpm);
    public HitWindows WindowsAtBpm(double bpm) => Family == JudgeFamily.O2Jam
        ? O2JamGrid.Uniform(TimingBpm(bpm), scale) : Windows;
    public double MaxTimeout => Family == JudgeFamily.O2Jam ? WindowsAtBpm(1).Late : LateTimeout;
    public bool NoRelease { get; }
    public bool ChargeNotes { get; }
    internal bool StableHolds { get; }
    internal bool LockUntilStart { get; }
    public bool TimedRelease => (ChargeNotes || Family is JudgeFamily.Osu or JudgeFamily.Quaver or JudgeFamily.O2Jam) && !NoRelease;
    private bool ExtendedTail => Style is JudgeStyle.OsuScoreV2 or JudgeStyle.OsuLazer or JudgeStyle.Quaver;
    public bool SplitHold => Profile.JudgeTails && (ChargeNotes || Family == JudgeFamily.O2Jam || ExtendedTail);
    public string Label => Profile.Label(OverallDifficulty);
    public string GradeName(Grade grade) => names[(int)grade];
    private readonly string[] names;
    private readonly double scale, speed, releaseScale, judgeScale;

    private static readonly string[] neko = ["PERFECT", "GREAT", "GOOD", "", "", "MISS"];
    private static readonly string[] bms = ["PGREAT", "GREAT", "GOOD", "BAD", "", "POOR"];
    private static readonly string[] osu = ["MAX", "300", "200", "100", "50", "MISS"];
    private static readonly string[] malody = ["BEST", "COOL", "GOOD", "", "", "MISS"];
    private static readonly string[] stepMania = ["MARVELOUS", "PERFECT", "GREAT", "GOOD", "BOO", "MISS"];
    private static readonly string[] etterna = ["MARVELOUS", "PERFECT", "GREAT", "GOOD", "BAD", "MISS"];
    private static readonly string[] o2 = ["COOL", "GOOD", "BAD", "", "", "MISS"];
    private static readonly string[] ez2Ac = ["KOOL", "COOL", "GOOD", "MISS", "", "FAIL"];
    private static readonly string[] quaver = ["MARVELOUS", "PERFECT", "GREAT", "GOOD", "OKAY", "MISS"];

    public JudgementRules(JudgementProfile profile, double chartOd = 5, ManiaModSet? mods = null, bool chargeNotes = false,
        double previewBpm = 120)
    {
        if (!profile.IsValid()) throw new ArgumentException("issue.judge.profile", nameof(profile));
        Profile = profile;
        PreviewBpm = TimingBpm(previewBpm);
        ChargeNotes = Family == JudgeFamily.Bms && chargeNotes;
        mods ??= ManiaModSet.Empty;
        O2Pills = Family == JudgeFamily.O2Jam && mods.GaugeMode == ManiaGaugeMode.Yokko;
        names = Family switch
        {
            JudgeFamily.Bms => bms, JudgeFamily.Osu => osu,
            JudgeFamily.Quaver => quaver, JudgeFamily.Ez2Ac => ez2Ac, JudgeFamily.O2Jam => o2,
            JudgeFamily.StepMania => stepMania, JudgeFamily.Malody => malody, JudgeFamily.Etterna => etterna, _ => neko
        };
        NoRelease = !profile.SupportsTailToggle || !profile.JudgeTails || mods.Contains(ManiaModId.NoRelease);
        StableHolds = Style == JudgeStyle.OsuStable && !NoRelease;
        LockUntilStart = Style == JudgeStyle.OsuScoreV2 ||
            Style == JudgeStyle.OsuStable && (!NoRelease || profile.IndependentHeadLock);
        speed = mods.HitWindowSpeedMultiplier;
        // Both mania clients keep real-time windows: convert to chart milliseconds once.
        scale = (Style == JudgeStyle.MalodyPc ? 1 : speed)
            / mods.HitWindowDifficultyMultiplier;
        judgeScale = profile.Level switch { 1 => 1.50, 2 => 1.33, 3 => 1.16, 5 => .84, 6 => .66, 7 => .50, 8 => .33, 9 => .20, _ => 1 };
        double od = double.IsFinite(chartOd) ? Math.Clamp(chartOd, 0, 10) : 5;
        OverallDifficulty = Family == JudgeFamily.Osu && profile.Level >= 0
            ? profile.Level / 10d : mods.EffectiveOverallDifficulty(od);
        bool classic = mods.Contains(ManiaModId.Classic) && !mods.Contains(ManiaModId.ScoreV2);
        BaseWindows = profile.Custom ?? Preset(1, false, false);
        Windows = profile.Custom?.Scale(scale) ??
            Preset(scale, classic, mods.DifficultyAdjustOverallDifficulty.HasValue);
        EarlyMiss = Family == JudgeFamily.Osu
            ? Math.Max(Windows.Early, OsuWindow(188, scale, classic)) : Windows.Early;
        LateTimeout = Family == JudgeFamily.Malody
            ? Math.Max(Windows.Late, (Style == JudgeStyle.MalodyV ? 170 : 160) * scale) : Windows.Late;
        // FNEX accepts an early FAIL. After the MISS window a pending head fails automatically.
        if (Family == JudgeFamily.Ez2Ac) EarlyMiss = 116.67 * scale;
        if (Family == JudgeFamily.Quaver)
        {
            EarlyMiss = Math.Max(Windows.Early, 164 * scale);
            LateTimeout = Math.Max(Windows.Late, 164 * scale);
        }

        releaseScale = profile.ReleasePercent / 100d;
        Release = !profile.SupportsTailToggle ? default :
            Family == JudgeFamily.Bms ? BmsTiming.Windows(profile, true, scale * releaseScale) :
            Windows.Scale((ExtendedTail ? 1.5 : 1) * releaseScale);
        if (profile.O2JamGrid) Release = O2JamGrid.Uniform(PreviewBpm, scale, release: true);
        EarlyReleaseMiss = Style == JudgeStyle.OsuLazer ? EarlyMiss * 1.5 * releaseScale : Release.Early;
        bool isBms = Family == JudgeFamily.Bms;
        ScratchWindows = isBms && profile.Custom == null ? BmsTiming.Windows(profile, false, scale, true) : Windows;
        ScratchRelease = isBms ? BmsTiming.Windows(profile, true, scale * releaseScale, true) : Release;
        ScratchTimeout = isBms ? ScratchWindows.Late : LateTimeout;
        // StepMania 5.1 applies TimingWindowScale to all windows, including mines and sustains.
        double sustainScale = Family == JudgeFamily.StepMania ? judgeScale * scale : speed;
        HoldGraceMs = UsesClosestRow ? 250 * sustainScale * releaseScale : 0;
        Mine = Family switch
        {
            JudgeFamily.StepMania => new(90 * sustainScale),
            JudgeFamily.Etterna => new(75 * speed, 0),
            JudgeFamily.Bms => default,
            _ => Windows.Perfect
        };
        RollMs = Judgement.RollIntervalMs * (UsesClosestRow ? sustainScale : 1);
    }

    private HitWindows Preset(double factor, bool classic, bool adjustOD)
    {
        switch (Family)
        {
            case JudgeFamily.Bms:
                return BmsTiming.Windows(Profile, false, factor);
            case JudgeFamily.Osu:
                double W(int value) => OsuWindow(value, factor, classic);
                double meh = W(151);
                return new(new(W(16)), new(W(64)), new(W(97)), new(W(127)),
                    new(meh, Style == JudgeStyle.OsuLazer ? meh : 0));
            case JudgeFamily.Malody:
                int offset = Profile.Level switch { 0 => 20, 1 => 10, 3 => -8, 4 => -16, _ => 0 };
                bool normal = Style == JudgeStyle.MalodyV;
                return new HitWindows(new((normal ? 45 : 36) + offset), new((normal ? 85 : 76) + offset),
                    new((normal ? 130 : 110) + offset)).Scale(factor);
            case JudgeFamily.StepMania:
                return new HitWindows(new(22.5), new(45), new(90), new(135), new(180)).Scale(judgeScale * factor);
            case JudgeFamily.Etterna:
                // The Boo / Miss boundary stays fixed when changing judge.
                return new HitWindows(new(22.5 * judgeScale), new(45 * judgeScale),
                    new(90 * judgeScale), new(135 * judgeScale), new(180)).Scale(factor);
            case JudgeFamily.O2Jam:
                return O2JamGrid.Uniform(PreviewBpm, factor);
            case JudgeFamily.Ez2Ac:
                return new HitWindows(new(16.67), new(33.33), new(83.33), new(100)).Scale(factor);
            case JudgeFamily.Quaver:
                return new HitWindows(new(18), new(43), new(76), new(106), new(127)).Scale(factor);
            default:
                if (classic)
                    return new(new(OsuWindow(16, factor, true)), new(OsuWindow(64, factor, true)),
                        new(OsuWindow(97, factor, true)));
                double shift = adjustOD ? 3 * (5 - OverallDifficulty) : 0;
                return new HitWindows(new(40 + shift), new(85 + shift), new(Judgement.WindowMs + shift)).Scale(factor);
        }
    }

    private double OsuWindow(int baseMs, double factor, bool classic)
    {
        bool legacy = Style != JudgeStyle.OsuScoreV2 && (Style != JudgeStyle.OsuLazer || classic);
        double od = legacy ? Math.Clamp(OverallDifficulty, 0, 10) : OverallDifficulty;
        // Compute MAX in tenths before flooring so OD9 yields 15, not 14.999… ms.
        double ms = baseMs == 16
            ? legacy ? 16 : (od <= 5 ? 224 - 6 * od : 249 - 11 * od) / 10
            : baseMs - 3 * od;
        return Math.Floor(ms * factor) + .5;
    }

    public bool EmptyPress(double error, bool scratch = false) => Family == JudgeFamily.Bms &&
        error >= -500 * speed && error <= (scratch ? 160 : 150) * speed;

    public bool BreaksCombo(Grade grade) => grade == Grade.Miss ||
        (Family is JudgeFamily.Etterna or JudgeFamily.StepMania or JudgeFamily.Bms && grade >= Grade.Ok) ||
        (Family == JudgeFamily.O2Jam && grade == Grade.Good);

    public Grade ReleaseGrade(Grade head, double pressError, double time, int target = 0, bool scratch = false)
    {
        if (!Profile.SupportsTailToggle) return head;
        double error = time - target;
        var tail = (scratch ? ScratchRelease : Release).RateAt(time, target);
        // Ordinary LN early drops are capped at BAD. CN and HCN have a separate POOR.
        if (Family == JudgeFamily.Bms && !ChargeNotes && !NoRelease && error < 0 && tail == Grade.Miss)
            return Grade.Ok;
        if (tail == Grade.Miss) return Grade.Miss;
        if (NoRelease || Family == JudgeFamily.Malody) return SplitHold ? Grade.Perfect : head;
        if (SplitHold) return tail;
        if (Style != JudgeStyle.OsuStable) return (Grade)Math.Max((int)head, (int)tail);

        return StableGrade(pressError, error);
    }

    // ScoreV1 uses a head limit and a combined error limit for a single LN result.
    internal Grade StableGrade(double pressError, double error)
    {
        double press = Math.Round(Math.Abs(pressError), MidpointRounding.AwayFromZero);
        double sum = press + Math.Round(Math.Abs(error) / releaseScale, MidpointRounding.AwayFromZero);
        for (int i = 0; i <= (int)Grade.Ok; i++)
        {
            double lenience = i == 0 ? 1.2 : i == 1 ? 1.1 : 1;
            var window = Windows[i];
            double headLimit = Math.Floor(window.Side(pressError)) * lenience;
            if (press <= headLimit && sum <= headLimit + Math.Floor(window.Side(error)) * lenience)
                return (Grade)i;
        }
        return Grade.Meh;
    }

    // The history key describes the effective timing, including custom widths and rate Mods.
    public string Fingerprint
    {
        get
        {
            string Window(int i) => string.Create(CultureInfo.InvariantCulture, $"{Windows[i].Early:R}/{Windows[i].Late:R}");
            return string.Create(CultureInfo.InvariantCulture,
                $"v1|{Style}|{Profile.Level}|{Profile.ReleasePercent}|{NoRelease}|{speed:R}|{EarlyMiss:R}|{LateTimeout:R}|") +
                string.Join(",", Enumerable.Range(0, Windows.Count).Select(Window)) + (ChargeNotes ? "|CN" : "") +
                (!Profile.SupportsTailToggle || Profile.JudgeTails ? "" : "|no-tails") + (Profile.MinesEnabled ? "" : "|no-mines") +
                (Family == JudgeFamily.Bms ? "|bms2" : "") + (Profile.O2JamGrid ? "|ojn192" : "") +
                (Profile.PreferPerfectHead ? "|perfect-head" : "") +
                (Profile.IndependentHeadLock ? "|head-lock" : "");
        }
    }

    // Etterna Wife3, normalised to one point per note. Custom grade boundaries leave the
    // selected judge's continuous accuracy curve intact.
    internal double Wife3(double error)
    {
        double ms = Math.Abs(error) / scale;
        if (ms <= 5 * judgeScale) return 1;
        double power = Math.Pow(judgeScale, .75);
        double zero = 65 * power;
        if (ms >= zero) return -2.75 * Math.Min(1, (ms - zero) / (180 * judgeScale - zero));
        // Abramowitz & Stegun 7.1.26, erf(x) for non-negative x.
        double x = (zero - ms) / (22.7 * power);
        double t = 1 / (1 + .3275911 * x);
        return 1 - Math.Exp(-x * x) * t * (.254829592 + t * (-.284496736 +
            t * (1.421413741 + t * (-1.453152027 + t * 1.061405429))));
    }
}
