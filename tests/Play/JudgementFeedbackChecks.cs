using YokkoNeko.Core.Play;
using YokkoNeko.Gameplay;

internal static class JudgementFeedbackChecks
{
    private static void Check(bool pass, string name)
    {
        if (!pass) throw new Exception("Judgement feedback: " + name);
    }

    public static void Run()
    {
        var ui = new JudgementFeedback();
        var rules = new JudgementRules(new(JudgeStyle.O2Jam));
        var result = new Result(1, 0, 0, 0, 1, 1);
        ui.Update(0, result, rules, Grade.Perfect, "COOL", true);
        Check(ui.Sample(40).Pulse == 1 && ui.Sample(145).Pulse == 0, "single strike");
        Check(ui.Sample(0) is { RatingLift: < 0, RatingScale: < 1, Opacity: 1 } &&
            ui.Sample(40) is { ComboScale: > 1.1f, ComboLift: > 0 } &&
            ui.Sample(145).ComboScale < 1 && ui.Sample(195).ComboScale == 1, "attack and settle");
        Check(ui.Sample(250) is { RatingLift: > 0, Opacity: > 0 and < 1 }, "rating floats away");
        float interrupted = ui.Sample(50).ComboScale;
        for (int i = 1; i <= 16; i++)
        {
            int count = 1 + i + i / 2;
            result = new(count, 0, 0, 0, count, count);
            ui.Update(i * 50, result, rules, Grade.Perfect, "COOL", false);
            if (i == 1) Check(ui.Sample(50).ComboScale == interrupted, "continuous entry into a stream");
            var frame = ui.Sample(i * 50 + 35);
            Check(frame.Pulse == 0 && frame.Opacity == 1 && frame.Text == "COOL", "30 notes/s");
        }
        result = new(34, 0, 0, 0, 34, 34);
        ui.Update(1100, result, rules, Grade.Perfect, "COOL", false);
        Check(ui.Sample(1140).Pulse == 0, "batched dense rows");
        ui.Update(1500, new(35, 1, 0, 0, 36, 36), rules, Grade.Perfect, "COOL", false);
        Check(ui.Sample(1540) is { Text: "GOOD", Pulse: 1 }, "worst grade of chord after rest");
        ui.Update(1550, new(35, 1, 1, 0, 0, 36), rules, Grade.Good, "BAD", false);
        Check(ui.Sample(1610) is { Text: "BAD", Fall: > 0 and < 1 }, "break fades previous count");
        ui.Update(1620, new(36, 1, 1, 0, 1, 36), rules, Grade.Perfect, "COOL", false);
        Check(ui.Sample(1620).ComboScale < 1 && ui.Sample(1680).ComboScale == 1,
            "new combo replaces outgoing digits even while the warning is visible");
        Check(ui.Sample(1700).Text == "BAD" && ui.Sample(1731).Text == "COOL", "warning and recovery");
        ui.Update(2000, new(36, 1, 1, 1, 0, 36), rules, Grade.Miss, "MISS", false);
        ui.Update(2000, new(37, 1, 1, 1, 1, 36), rules, Grade.Perfect, "COOL", false);
        Check(ui.Sample(2220).Text == "MISS", "chord split between snapshots");
        ui.Update(double.NegativeInfinity, default, rules, default, "", true);
        Check(ui.Sample(0) is { Opacity: 0, Text: "" }, "restart");
        ui.Update(10, new(0, 1, 0, 0, 1, 1), new(new(JudgeStyle.MalodyPc)), Grade.Great, "COOL", false);
        Check(ui.Sample(50) is { Text: "COOL", Pulse: 1 } && ui.Sample(510).Opacity == 0, "other ruleset");
        Console.WriteLine("Judgement feedback checks passed");
    }
}
