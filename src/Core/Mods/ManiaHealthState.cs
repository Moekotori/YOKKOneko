using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

public enum Failure { None, Health, SuddenDeath, Perfect, Accuracy }

// Adapted to one result per Neko note from YOKKO ManiaHealthState.
// Gauge tables from SK-la/Ez2Lazer ecb85832fca6f7d3731079fa474df2f44bd34101 (MIT).
// Default deltas from ppy/osu 9f227ed28b6c8ba46dfea1f000f778d8b2827ad0 (MIT).
public sealed class ManiaHealthState(PlayChart chart, ManiaModSet mods, int extraTails = 0)
{
    private readonly double drain = mods.EffectiveDrainRate(chart.DrainRate);
    private readonly ManiaGaugeMode gauge = mods.GaugeMode;
    // A mine can only add a miss. Avoiding one never earns a point.
    private int scorable = chart.Count + extraTails - chart.MineCount;
    public double Value { get; private set; } = 1;
    public int Lives { get; private set; } = mods.Contains(ManiaModId.Easy) ? 2 : 0;
    public Failure Failed { get; private set; }
    // Preserve the existing finish-any-song behaviour outside gauge/difficulty challenges.
    public bool Enabled { get; } = mods.GaugeMode != ManiaGaugeMode.Yokko ||
        mods.Contains(ManiaModId.Easy) || mods.Contains(ManiaModId.HardRock) ||
        mods.Contains(ManiaModId.DifficultyAdjust) || mods.Contains(ManiaModId.NoFail);

    public void Apply(Grade grade, Result result, bool hitMine = false, byte mineDamage = 0)
    {
        if (hitMine && result.Style != JudgeStyle.Etterna) scorable++;
        var gaugeGrade = grade is Grade.Ok or Grade.Meh ?
            (result.Style is JudgeStyle.OsuStable or JudgeStyle.OsuLazer ? Grade.Good : Grade.Miss) : grade;
        Value = Math.Clamp(Value + (hitMine && mineDamage != 0 ? -mineDamage / 200d : Delta(gaugeGrade)), 0, 1);
        if (mods.Contains(ManiaModId.Perfect) && grade > (mods.PerfectRequirePerfectHits ? Grade.Perfect : Grade.Great))
            Failed = Failure.Perfect;
        else if (grade == Grade.Miss && mods.Contains(ManiaModId.SuddenDeath))
            Failed = Failure.SuddenDeath;
        else if (mods.Contains(ManiaModId.AccuracyChallenge) &&
            (mods.AccuracyChallengeMode == ManiaAccuracyMode.Standard ? result.Accuracy :
                result.MaximumAccuracy(scorable)) < mods.AccuracyChallengeMinimum)
            Failed = Failure.Accuracy;
        CheckFailure();
    }

    // A hell charge changes only the gauge, never the combo, EX or accuracy.
    internal void ChargeTick(bool held)
    {
        Value = Math.Clamp(Value + Delta(held ? Grade.Great : Grade.Miss) * .5, 0, 1);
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
