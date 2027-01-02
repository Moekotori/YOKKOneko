using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

public enum Failure { None, Health, SuddenDeath, Perfect, Accuracy }

// Adapted to one result per Neko note from YOKKO ManiaHealthState.
// Gauge tables from SK-la/Ez2Lazer ecb85832fca6f7d3731079fa474df2f44bd34101 (MIT).
// Default deltas from ppy/osu 9f227ed28b6c8ba46dfea1f000f778d8b2827ad0 (MIT).
public sealed class ManiaHealthState(PlayChart chart, ManiaModSet mods, int extraTails = 0,
    JudgeFamily family = JudgeFamily.Neko, double? bmsGauge = null)
{
    private readonly double drain = mods.EffectiveDrainRate(chart.DrainRate);
    private readonly ManiaGaugeMode gauge = mods.GaugeMode;
    // Mines never earn points. Only some rules count triggered mines as extra misses.
    private int scorable = chart.Count + extraTails - chart.MineCount;
    public double Value { get; private set; } = bmsGauge ?? (family == JudgeFamily.StepMania && mods.GaugeMode == ManiaGaugeMode.Yokko ? .5 : 1);
    public int Lives { get; private set; } = mods.Contains(ManiaModId.Easy) ? 2 : 0;
    public Failure Failed { get; private set; }
    public bool Enabled { get; } = bmsGauge.HasValue || family is JudgeFamily.Osu or JudgeFamily.StepMania or JudgeFamily.Ez2Ac or JudgeFamily.O2Jam || mods.GaugeMode != ManiaGaugeMode.Yokko ||
        mods.Contains(ManiaModId.Easy) || mods.Contains(ManiaModId.HardRock) ||
        mods.Contains(ManiaModId.DifficultyAdjust) || mods.Contains(ManiaModId.NoFail);

    internal double MaximumAccuracy(Result result) => result.MaximumAccuracy(scorable);

    public void Apply(Grade grade, Result result, bool hitMine = false, byte mineDamage = 0)
    {
        if (hitMine && family is not (JudgeFamily.Etterna or JudgeFamily.StepMania or JudgeFamily.Bms)) scorable++;
        var gaugeGrade = grade is Grade.Ok or Grade.Meh ?
            (family == JudgeFamily.Osu ? Grade.Good : Grade.Miss) : grade;
        double change = hitMine && mineDamage != 0 ? -mineDamage / 200d :
            bmsGauge.HasValue ? BmsGradeGauge.Change(grade, Value) :
            family == JudgeFamily.StepMania && gauge == ManiaGaugeMode.Yokko ? StepDelta(grade, hitMine) :
            family == JudgeFamily.O2Jam && gauge == ManiaGaugeMode.Yokko ? O2Delta(result.Style, grade) :
            family == JudgeFamily.Ez2Ac && gauge == ManiaGaugeMode.Yokko ? Ez2AcDelta(grade) : Delta(gaugeGrade);
        Value = Math.Clamp(Value + change, 0, 1);
        if (mods.Contains(ManiaModId.Perfect) && grade > (mods.PerfectRequirePerfectHits ? Grade.Perfect : Grade.Great))
            Failed = Failure.Perfect;
        else if (grade == Grade.Miss && mods.Contains(ManiaModId.SuddenDeath))
            Failed = Failure.SuddenDeath;
        else if (mods.Contains(ManiaModId.AccuracyChallenge) &&
            (mods.AccuracyChallengeMode == ManiaAccuracyMode.Standard ? result.Accuracy :
                MaximumAccuracy(result)) < mods.AccuracyChallengeMinimum)
            Failed = Failure.Accuracy;
        CheckFailure();
    }

    internal void EmptyPress()
    {
        if (!bmsGauge.HasValue) return;
        Value = Math.Max(0, Value + BmsGradeGauge.Change(Grade.Ok, Value));
        CheckFailure();
    }

    // A hell charge changes only the gauge, never the combo, EX or accuracy.
    internal void ChargeTick(bool held)
    {
        var grade = held ? Grade.Great : Grade.Miss;
        Value = Math.Clamp(Value + (bmsGauge.HasValue ? BmsGradeGauge.Change(grade, Value) : Delta(grade)) * .5, 0, 1);
        CheckFailure();
    }

    private void CheckFailure()
    {
        if (Failed == Failure.None && Enabled && Value <= 0 && !mods.Contains(ManiaModId.NoFail) && !mods.IsCinema)
            Failed = Failure.Health;
        if (Failed != Failure.None && Lives > 0)
        {
            Lives--;
            Value = 1;
            Failed = Failure.None;
        }
    }

    internal void SustainHeld()
    {
        if (family == JudgeFamily.StepMania && gauge == ManiaGaugeMode.Yokko && !bmsGauge.HasValue)
            Value = Math.Min(1, Value + .008);
    }

    private static double StepDelta(Grade grade, bool mine) => mine ? -.16 : grade switch
    {
        Grade.Perfect or Grade.Great => .008, Grade.Good => .004, Grade.Ok => 0, Grade.Meh => -.04, _ => -.08
    };

    private static double O2Delta(JudgeStyle style, Grade grade) => style switch
    {
        JudgeStyle.O2JamEasy => grade switch
        {
            Grade.Perfect => .003, Grade.Great => .002, Grade.Good => -.010, _ => -.05
        },
        JudgeStyle.O2JamHard => grade switch
        {
            Grade.Perfect => .001, Grade.Great => 0, Grade.Good => -.005, _ => -.03
        },
        _ => grade switch
        {
            Grade.Perfect => .002, Grade.Great => .001, Grade.Good => -.007, _ => -.04
        }
    };

    // The native FNEX gauge distinguishes MISS from FAIL. Explicit gauge Mods still take precedence.
    private static double Ez2AcDelta(Grade grade) => grade switch
    {
        Grade.Perfect => .004, Grade.Great => .003, Grade.Good => .001, Grade.Ok => -.03, _ => -.05
    };

    private double Delta(Grade grade) => gauge switch
    {
        ManiaGaugeMode.IidxHard => grade == Grade.Miss ? (Value <= .3 ? -.045 : -.09) :
            grade == Grade.Good ? 0 : .0016,
        ManiaGaugeMode.Lr2Hard => grade == Grade.Miss ? (Value <= .3 ? -.06 : -.10) :
            grade == Grade.Good ? .0005 : .001,
        ManiaGaugeMode.BeatorajaHard => grade switch
        {
            Grade.Miss => -.1 * Math.Clamp(.6 + (Value - .3) * 2, .6, 1),
            Grade.Good => .0003, Grade.Great => .0012, _ => .0015
        },
        _ => grade switch
        {
            Grade.Miss => -(drain + 1) * .0075,
            Grade.Good => .004 - drain * .0004,
            Grade.Great => .005 - drain * .0005,
            _ => .0055 - drain * .0005
        }
    };
}
