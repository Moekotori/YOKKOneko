namespace YokkoNeko.Core.Play;

public enum Grade { Perfect, Great, Good, Ok, Meh, Miss }

public readonly record struct Result(int Perfect, int Great, int Good, int Miss, int Combo, int MaxCombo)
{
    public int Ok { get; init; }
    public int Meh { get; init; }
    public int AvoidedMines { get; init; }
    public int EmptyPresses { get; init; }
    public int HoldDrops { get; init; }
    public int MineHits { get; init; }
    public JudgeStyle Style { get; init; }
    private double WifePoints { get; init; }
    private int Judged => Perfect + Great + Good + Ok + Meh + Miss;
    public int Count => Judged + AvoidedMines + MineHits;
    public double Accuracy => MaximumAccuracy(Judged);
    public int Hits(Grade grade) => grade switch
    {
        Grade.Perfect => Perfect, Grade.Great => Great, Grade.Good => Good,
        Grade.Ok => Ok, Grade.Meh => Meh, Grade.Miss => Miss, _ => 0
    };

    // Keep discrete judgements in exact units until the final division so meeting an
    // accuracy challenge threshold exactly cannot fail due to accumulation error.
    private (double Earned, int Unit) Points => Style switch
    {
        JudgeStyle.Bms7 or JudgeStyle.Bms5 => (Perfect * 2 + Great, 2),
        JudgeStyle.OsuStable or JudgeStyle.OsuLazer =>
            (Perfect * OsuMax + Great * 300 + Good * 200 + Ok * 100 + Meh * 50, OsuMax),
        JudgeStyle.MalodyPc or JudgeStyle.MalodyV or JudgeStyle.MalodyPro =>
            (Perfect * 4 + Great * 3 + Good, 4),
        JudgeStyle.Etterna => (WifePoints, 1),
        JudgeStyle.Quaver => (Perfect * 400 + Great * 393 + Good * 260 + Ok * 100 - Meh * 400 - Miss * 200, 400),
        _ => (Perfect * 10 + Great * 7 + Good * 3, 10)
    };
    private int OsuMax => Style == JudgeStyle.OsuLazer ? 305 : 300;

    internal double MaximumAccuracy(int total)
    {
        var (earned, unit) = Points;
        return total == 0 ? (earned < 0 ? 0 : 1) :
            Math.Clamp((earned + unit * (total - Judged)) / (unit * (double)total), 0, 1);
    }

    public int Score(int total)
    {
        var (earned, unit) = Points;
        int scorable = total - AvoidedMines - MineHits;
        return scorable == 0 ? (earned < 0 ? 0 : 1_000_000) :
            (int)Math.Round(Math.Max(0, earned) * 1_000_000 / (unit * (double)scorable));
    }

    internal Result Add(Grade grade, JudgementRules rules, double error, bool hitMine)
    {
        // Wife3 subtracts mine points without adding a scorable tap or breaking combo.
        if (hitMine && rules.Style == JudgeStyle.Etterna)
            return this with { Style = rules.Style, MineHits = MineHits + 1, WifePoints = WifePoints - 3.5 };
        int combo = rules.BreaksCombo(grade) ? 0 : Combo + 1;
        return this with
        {
            Style = rules.Style,
            Perfect = Perfect + (grade == Grade.Perfect ? 1 : 0),
            Great = Great + (grade == Grade.Great ? 1 : 0),
            Good = Good + (grade == Grade.Good ? 1 : 0),
            Ok = Ok + (grade == Grade.Ok ? 1 : 0),
            Meh = Meh + (grade == Grade.Meh ? 1 : 0),
            Miss = Miss + (grade == Grade.Miss ? 1 : 0),
            Combo = combo, MaxCombo = Math.Max(MaxCombo, combo),
            WifePoints = rules.Style != JudgeStyle.Etterna ? 0 :
                WifePoints + (grade == Grade.Miss ? -2.75 : rules.Wife3(error))
        };
    }

    internal Result DropHold() => this with { Combo = 0, HoldDrops = HoldDrops + 1, WifePoints = WifePoints - 2.25 };
}
