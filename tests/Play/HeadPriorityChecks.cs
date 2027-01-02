using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

static class HeadPriorityChecks
{
    private static void Check(bool pass, string name)
    {
        if (!pass) throw new Exception("Head priority: " + name);
    }

    public static void Run()
    {
        var menu = new JudgementSelection();
        menu.Context(new(8), null);
        var taps = new PlayChart(4, [new(0, 1000, 1000), new(0, 1100, 1100)]);
        foreach (var style in new[] { JudgeStyle.Neko, JudgeStyle.O2Jam, JudgeStyle.O2JamEasy, JudgeStyle.O2JamHard,
                     JudgeStyle.MalodyPc, JudgeStyle.MalodyV, JudgeStyle.MalodyPro, JudgeStyle.Quaver })
        {
            menu.SelectStyle(style);
            var profile = menu.Request.Resolve(new(8), null);
            var judge = new Judgement(taps, profile: profile) { Timings = new() };
            Check(judge.Apply(new(1095, 0, true))?.StartMs == 1100 &&
                judge.Result is { Miss: 1, Perfect: 1, Combo: 1 } && judge.Timings.Total == 1 &&
                judge.Timings.TryGetHitSince(0, out var hit) && hit.ErrorMs == -5, $"single edge {style}");
            var old = new Judgement(taps, profile: profile with { PreferPerfectHead = false });
            Check(old.Apply(new(1095, 0, true))?.StartMs == 1000 &&
                judge.Rules.Fingerprint != old.Rules.Fingerprint, $"legacy {style}");
        }
        Check(menu.SetLevel(90) && menu.Active.PreferPerfectHead, "pinned window");
        menu.SelectStyle(JudgeStyle.O2Jam);
        var o2 = menu.Active;
        var first = new Judgement(taps, profile: o2);
        Check(first.Apply(new(1062.5, 0, true))?.StartMs == 1000, "both COOL, inclusive first edge");
        var gap = new Judgement(new(4, [new(0, 1000, 1000), new(0, 1200, 1200)]), profile: o2);
        Check(gap.Apply(new(1120, 0, true))?.StartMs == 1000, "neither COOL");
        var grid = JudgementConversion.Match(JudgeStyle.O2Jam, new(null, IsO2Jam: true));
        var change = new PlayChart(7, [new(0, 900, 900), new(0, 1020, 1020)],
            new([new(0, 500), new(1000, 250)]));
        // At 977.5, the next head is 22.5 ms at 120 BPM + 20 ms at 240 BPM away.
        Check(new Judgement(change, profile: grid).Apply(new(977.5, 0, true))?.StartMs == 1020 &&
            new Judgement(change, profile: grid).Apply(new(977.49, 0, true))?.StartMs == 900,
            "OJN uses the candidate's own beat boundary");
        var stack = new PlayChart(4, [new(0, 1000, 1000), new(0, 1000, 1000), new(0, 1100, 1100)],
            allowStacks: true);
        Check(new Judgement(stack, profile: o2).Apply(new(1100, 0, true))?.StartMs == 1000, "shared press");

        var chart = new PlayChart(4, Enumerable.Range(0, 15).Select(i => new Note(1, i * 300, i * 300))
            .Concat([new(0, 5000, 5000), new(0, 5140, 5140), new(0, 5280, 5280), new(0, 5420, 5420)]),
            new([new(0, 60000d / 215)]));
        foreach (int step in new[] { 5, 33, 10000 })
        {
            var judge = new Judgement(chart, profile: o2);
            for (int i = 0; i < 15; i++)
            {
                judge.Apply(new(i * 300, 1, true));
                judge.Apply(new(i * 300 + 1, 1, false));
            }
            foreach (double time in new[] { 5119.1, 5270, 5393.8 })
            {
                while (judge.TimeMs + step < time) judge.Advance(judge.TimeMs + step);
                judge.Apply(new(time, 0, true));
                judge.Apply(new(time + 1, 0, false));
            }
            judge.Advance(6000);
            Check(judge.Result is { Miss: 1, Perfect: 18, Combo: 3 } &&
                judge.O2 is { Pills: 1, Rescues: 0, Streak: 3 }, $"no pill cascade {step}");
        }
        var hold = new Judgement(new(4, [new(0, 1000, 1800), new(0, 1900, 2100)]), profile: o2);
        hold.Apply(new(1000, 0, true));
        hold.Apply(new(1200, 0, false));
        Check(hold.Apply(new(1890, 0, true))?.StartMs == 1900, "lost tail yields to next head");
        hold.Apply(new(2100, 0, false));
        Check(hold.Result is { Perfect: 3, Miss: 1, Combo: 2 }, "no duplicate tail");
        CheckStartedHeads();
        CheckBrokenHolds();
    }

    private static void CheckStartedHeads()
    {
        var pair = new PlayChart(4, [new(0, 1000, 1000), new(0, 1080, 1080)]);
        foreach (var style in new[] { JudgeStyle.OsuLazer, JudgeStyle.Ez2Ac })
        {
            var profile = JudgementConversion.Match(style, default);
            var early = new Judgement(pair, profile: profile);
            var exact = new Judgement(pair, profile: profile);
            Check(early.Apply(new(1079.99, 0, true))?.StartMs == 1000 &&
                exact.Apply(new(1080, 0, true))?.StartMs == 1080 &&
                exact.Result is { Perfect: 1, Miss: 1 }, $"switch at the row {style}");
        }
        var fnex = JudgementConversion.Match(JudgeStyle.Ez2Ac, default);
        var hold = new Judgement(new(7, [new(0, 1000, 1000), new(0, 1080, 1580)]), profile: fnex);
        hold.Apply(new(1080, 0, true));
        hold.Apply(new(1580, 0, false));
        Check(hold.Result is { Miss: 1, Perfect: 1, ComboTicks: 3, Count: 2 }, "FNEX body after skipped tap");

        var menu = new JudgementSelection();
        menu.SelectStyle(JudgeStyle.OsuStable);
        menu.SetOd(50);
        menu.SetJudgeTails(false);
        var stable = new Judgement(pair, profile: menu.Active);
        stable.Apply(new(910, 0, true));
        stable.Apply(new(925, 0, false));
        Check(stable.Apply(new(970, 0, true)) == null && stable.Result.Count == 1, "stable lock without tails");
        stable.Apply(new(990, 0, false));
        Check(stable.Apply(new(1080, 0, true))?.StartMs == 1080, "stable unlock");
    }

    private static void CheckBrokenHolds()
    {
        var chart = new PlayChart(4, [new(0, 1000, 1800), new(0, 1860, 1860)]);
        foreach (var style in new[] { JudgeStyle.OsuStable, JudgeStyle.OsuScoreV2, JudgeStyle.Quaver })
        {
            var profile = JudgementConversion.Match(style, default);
            Judgement Drop(JudgementProfile rules)
            {
                var judge = new Judgement(chart, profile: rules);
                judge.Apply(new(1000, 0, true));
                judge.Apply(new(1200, 0, false));
                return judge;
            }
            var live = Drop(profile);
            Check(live.Apply(new(1860, 0, true))?.StartMs == 1860 && live.Result.Miss == 1 &&
                live.Result.Count == live.Total && live.LastGrade == Grade.Perfect, $"jack after drop {style}");
            var regrip = Drop(profile);
            Check(regrip.Apply(new(1600, 0, true)) == null && regrip.Sustaining(0), $"body re-grip {style}");
            var old = Drop(profile with { IndependentHeadLock = false });
            Check(old.Apply(new(1860, 0, true)) == null &&
                live.Rules.Fingerprint != old.Rules.Fingerprint, $"legacy hold {style}");
        }
    }
}
