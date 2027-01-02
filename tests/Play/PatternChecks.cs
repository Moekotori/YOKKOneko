using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Difficulty;

internal static class PatternChecks
{
    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new Exception(reason);
    }

    private static PlayChart Repeat(int keys, params int[] masks) => new(keys,
        from row in Enumerable.Range(0, 96)
        from lane in Enumerable.Range(0, keys)
        where (masks[row % masks.Length] & (1 << lane)) != 0
        select new Note(lane, row * 125, row * 125));

    private static ChartPattern Read(PlayChart chart, ManiaModSet? mods = null, MsdCalculator? calc = null) =>
        PreviewAnalysis.Build(chart, mods ?? ManiaModSet.Empty, 0, calc, default, StarAlgorithm.Osu).Pattern;

    public static void Run(bool native)
    {
        var stream = Repeat(4, 1, 2, 4, 8);
        var jumps = Repeat(4, 3, 12);
        var jacks = Repeat(4, 1);
        var chords = Repeat(4, 3, 6, 12, 9);
        var seven = Repeat(7, 1, 2, 4, 8, 16, 32, 64);
        var centre = Repeat(7, 8);
        Check(Read(stream).Primary == PatternSkill.Stream && Read(jumps).Primary == PatternSkill.Jumpstream &&
            Read(jacks).Primary == PatternSkill.Jack && Read(chords).Primary == PatternSkill.Chordjack &&
            Read(Repeat(7, 7, 112)).Primary == PatternSkill.Handstream, "Structural patterns");
        Check(Read(centre) is { Primary: PatternSkill.Jack, Msd: null }, "7K centre without native calculator");
        var shortChart = new PlayChart(4, [new(0, 0, 0), new(1, 0, 0)]);
        Check(Read(shortChart).Primary == PatternSkill.None, "Single chord has no pattern");
        var special = new PlayChart(7, [
            new(1, 100, 250), new(0, -300, -300) { Kind = NoteKind.Mine }, new(2, -100, -100),
            new(6, 100, 100), new(3, 100, 100) { Kind = NoteKind.Lift }, new(1, 500, 500)
        ]);
        foreach (var sample in new[] { stream, jumps, seven, centre, special, chords })
        {
            var options = new ManiaModSet([ManiaModId.DoubleTime]);
            var full = ChartDifficulty.Analyze(sample, options, algorithm: StarAlgorithm.Osu).Rows;
            var quick = ChartDifficulty.AnalyzePattern(sample, options, default).Rows;
            Check(full.Rows.SequenceEqual(quick.Rows) && full.HoldRatio == quick.HoldRatio &&
                full.FirstHeadMs == quick.FirstHeadMs && full.Rate == quick.Rate, "Fixed pattern merge matches preview");
        }
        var mixed = new PlayChart(4, [
            new(0, -500, -500) { Kind = NoteKind.Mine }, new(1, -400, -400) { Kind = NoteKind.Lift },
            new(0, 0, 0), .. Enumerable.Range(0, 96).Select(i =>
                new Note(i % 4, i * 125, i * 125 + (i % 12 == 0 ? 500 : 0)))
        ], allowStacks: true);
        var (rating, rows, _) = ChartDifficulty.Analyze(mixed, ManiaModSet.Empty, algorithm: StarAlgorithm.Osu);
        Check(rows.Rows.Length == 96 && rows.Rows[0] == new PatternRow(1, 0) && rows.HoldRatio == 8d / 96,
            "Deduplicate heads and ignore mines, lifts and tails");
        Check(rating == ChartDifficulty.Calculate(mixed, ManiaModSet.Empty, algorithm: StarAlgorithm.Osu),
            "Pattern capture must not change stars");
        Check(Read(mixed, new([ManiaModId.HoldOff])).HoldRatio == 0, "Analyze transformed notes");
        var ramp = ChartDifficulty.AnalyzePattern(stream, new([ManiaModId.WindUp]), default).Rows;
        Check(ramp.Rate == 1 && ramp.Rows[^1].Seconds < rows.Rows[^1].Seconds, "Ramp uses integrated time");
        var fake = ChartPattern.Estimate(rows, [99, 5, 11, 10, 1, 4, 0, 9]);
        Check(fake.Primary == PatternSkill.Jumpstream && fake.Secondary == PatternSkill.Handstream,
            "Overall excluded, close secondary shown");
        Check(ChartPattern.Estimate(rows, new float[8]).Msd == null, "Rejected native chart");
        DanChecks.Run();
        Console.WriteLine("4K/7K pattern rows, rates, classification and fallback passed");
        if (!native) return;

        var result = Read(mixed, calc: MinaCalc.TryRate);
        float[] expected = [8.4085007f, 8.4085007f, 5.0600004f, 4.5800004f, 6.8258667f, 4.82f, 6.02f, 7.3f];
        Check(result.Primary == PatternSkill.Stream && result.Msd is { Length: 8 } scores &&
            scores.Zip(expected).All(pair => Math.Abs(pair.First - pair.Second) < .00001), "YOKKO v515 reference");
        Check(Read(stream, new([ManiaModId.DoubleTime]), MinaCalc.TryRate).Msd?[0] > expected[0], "Native DT");
        Check(Read(jumps, calc: MinaCalc.TryRate).Primary == PatternSkill.Jumpstream &&
            Read(jacks, calc: MinaCalc.TryRate).Primary == PatternSkill.Jack &&
            Read(chords, calc: MinaCalc.TryRate).Primary == PatternSkill.Chordjack &&
            Read(seven, calc: MinaCalc.TryRate) is { Primary: PatternSkill.Stream, Msd.Length: 8 }, "Native skills");
        Console.WriteLine("MinaCalc v515 reference, skillsets, DT and 7K passed");
    }
}
