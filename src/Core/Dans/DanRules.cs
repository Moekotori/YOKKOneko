using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

public enum DanFamily { Local, Reform, LongNoteV2, Jinjin, Rgvl, Malody, Celestial, Signicial }
public enum DanPause { Never, BetweenSongs, Anytime }
public enum DanVerdict { Incomplete, Failed, Paused, Below, Hp, Prerequisite, Clear, Overclear, Master, Easy, Hard, Halo }

// Thresholds are in hundredths of a percent. Compare the original weighted
// fraction before formatting. Never average percentages from individual songs.
public sealed record DanRules(DanFamily Family, int Target, JudgeStyle Style, DanPause Pause)
{
    public int Required { get; init; } = 1;
    public int Easy { get; init; }
    public int Master { get; init; }
    public bool MalodyV3 { get; init; }
    public bool Halo { get; private init; }
    public DanRules WithHalo(bool active) => MalodyV3 ? this with { Halo = active } : this;
    public int Element { get; init; }
    public bool Independent => Required > 1 || Family == DanFamily.Celestial;
    public bool ScoreV2 => Family == DanFamily.LongNoteV2;
    public string ClearKey => Family == DanFamily.Celestial ? "Celestial" :
        FormattableString.Invariant($"{Family}/{Element}/{Target}/{Style}/{Pause}") + (Halo ? "/Halo" : "");
    public JudgementProfile Profile => Family != DanFamily.Malody ? JudgementProfile.Preset(Style) :
        Style == JudgeStyle.MalodyPc ? new(Style, Halo ? 2 : 1) : new(Style, Halo ? 4 : 2);

    public static DanRules Celestial(int tier, bool lazer)
    {
        var (required, easy) = tier switch
        {
            0 => (1, 0), 1 => (3, 0), 2 => (4, 0),
            3 or 4 => (5, 4), 5 => (6, 5), 6 => (8, 6),
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };
        return new(DanFamily.Celestial, lazer ? 9600 : 9700,
            lazer ? JudgeStyle.OsuLazer : JudgeStyle.OsuStable, DanPause.Never)
            { Required = required, Easy = easy };
    }

    // Keep the user's settings immutable. Assist, automation, custom windows,
    // lower rates and pattern-changing mods can never enter a scored attempt.
    public bool Allows(ManiaModId id) => id switch
    {
        ManiaModId.Mirror => Family != DanFamily.Malody || MalodyV3,
        ManiaModId.ConstantSpeed => Family == DanFamily.Malody,
        ManiaModId.SuddenDeath or ManiaModId.Perfect => Family is DanFamily.Jinjin or DanFamily.LongNoteV2 or
            DanFamily.Rgvl or DanFamily.Celestial,
        ManiaModId.Hidden or ManiaModId.FadeIn or ManiaModId.Flashlight or ManiaModId.HardRock or
            ManiaModId.DoubleTime or ManiaModId.Nightcore => Family is not (DanFamily.Malody or DanFamily.Local),
        _ => false
    };

    public ManiaModSet ResolveMods(ManiaModSet selection)
    {
        var allowed = selection.Mods.Where(id => Allows(id) && (id switch
        {
            ManiaModId.DoubleTime or ManiaModId.Nightcore => selection.PlaybackRate == 1.5,
            _ => true
        }));
        if (ScoreV2) allowed = allowed.Append(ManiaModId.ScoreV2);
        return new(allowed);
    }

    // The same prerequisite affects both the live target and the final verdict.
    public double ClearAccuracy(bool prerequisite) =>
        Element > 1 && !prerequisite ? Math.Max(.98, Target / 10000d) : Target / 10000d;

    public DanVerdict Evaluate(double accuracy, bool prerequisite = true)
    {
        if (Master > 0 && accuracy >= Master / 10000d) return DanVerdict.Master;
        if (Master > 0 && accuracy >= .97) return DanVerdict.Overclear;
        if (accuracy < Target / 10000d) return Master > 0 ? DanVerdict.Hp : DanVerdict.Below;
        if (accuracy < ClearAccuracy(prerequisite)) return DanVerdict.Prerequisite;
        return Halo ? DanVerdict.Halo : DanVerdict.Clear;
    }

    public DanVerdict Completion(int passed) => passed >= Required
        ? Family == DanFamily.Celestial ? DanVerdict.Hard : DanVerdict.Clear
        : Easy > 0 && passed >= Easy ? DanVerdict.Easy : DanVerdict.Incomplete;
}
