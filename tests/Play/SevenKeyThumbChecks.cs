using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Windows.Difficulty;

internal static class SevenKeyThumbChecks
{
    private static void Check(bool pass, string name)
    {
        if (!pass) throw new Exception("7K thumb: " + name);
    }

    private static PatternRows Rows(params int[] masks)
    {
        var chart = new PlayChart(7,
            from row in Enumerable.Range(0, 96)
            from lane in Enumerable.Range(0, 7)
            where (masks[row % masks.Length] & (1 << lane)) != 0
            select new Note(lane, row * 125, row * 125));
        return ChartDifficulty.Analyze(chart, ManiaModSet.Empty, algorithm: StarAlgorithm.Neko).Rows;
    }

    private static float[] Msd(PatternRows rows) =>
        MinaCalc.TryRate(rows, default) ?? throw new Exception("Missing 7K MSD");
    private static float[] Ssr(PatternRows rows) =>
        MinaCalc.TryScore(rows, .95, default) ?? throw new Exception("Missing 7K SSR");

    public static async Task Run(string directory)
    {
        var middle = Rows(8);
        var edge = Rows(1);
        var jack = Msd(middle);
        Check(jack.SequenceEqual(Msd(edge)) && Ssr(middle).SequenceEqual(Ssr(edge)) &&
            ChartPattern.Estimate(middle, jack).Primary == PatternSkill.Jack, "one jack, one finger, no double count");
        Check(Msd(middle.AtRate(1.5))[5] > jack[5] && Ssr(middle.AtRate(1.5))[5] > Ssr(middle)[5], "rate");
        Check(Msd(Rows(9, 10, 12, 10)).SequenceEqual(Msd(Rows(65, 66, 68, 66))),
            "middle plus busy left fingers behaves like a single free right finger");
        Check(Msd(Rows(1, 2, 4, 8)).SequenceEqual(Msd(Rows(1, 2, 4, 64))), "nearby load breaks chord ties");
        Check(Msd(Rows(9, 1, 2, 72, 64, 32)).SequenceEqual(Msd(Rows(17, 1, 2, 68, 64, 32))),
            "separate centre chords can choose opposite thumbs");
        Check(Msd(Rows(9, 10, 12, 8, 24, 40, 72, 8))[5] > .9 * jack[5],
            "fast middle jack survives alternating side load");
        Check(Msd(Rows(127))[0] > Msd(Rows(119))[0], "middle note inside a seven-key chord");
        var ordinary = Msd(Rows(1, 2, 4, 16, 32, 64));
        Check(Math.Abs(ordinary[0] - 6.437428) < .00001, "no-centre v515 reference");
        var trill = Enumerable.Range(0, 96).Select(i => 1 << (i % 2)).ToArray();
        float bracket = Msd(Rows(trill))[3];
        trill[48] |= 8;
        Check(Math.Abs(Msd(Rows(trill))[3] - bracket) < .25, "one middle note cannot move the hard trill pair");
        int[] asymmetric = [9, 10, 2, 64, 56, 4, 2, 33, 12, 16, 36, 8, 5];
        int Reverse(int mask) => Enumerable.Range(0, 7).Sum(i => ((mask >> i) & 1) << (6 - i));
        var source = Rows(asymmetric);
        var mirror = Rows(asymmetric.Select(Reverse).ToArray());
        Check(Msd(source).SequenceEqual(Msd(mirror)) && Ssr(source).SequenceEqual(Ssr(mirror)), "mirror symmetry");

        // Exercise a real import, old cache and old profile together. A previous
        // six-column rating must not masquerade as the new seven-column result.
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "sample.ogg"), [0]);
        string rows = string.Join(",\n", Enumerable.Repeat(string.Join('\n', Enumerable.Repeat("0001000", 16)), 6));
        File.WriteAllText(Path.Combine(directory, "thumb.ssc"),
            "#TITLE:Thumb;#MUSIC:sample.ogg;#BPMS:0=120;#NOTEDATA:;#STEPSTYPE:kb7-single;#METER:1;#NOTES:\n" + rows + ";");
        var index = new SongIndex(await ChartScanner.ScanAsync(directory));
        string id = SongHistory.Identity(index.Charts.Single());
        var old = new LocalScore(id, 1, .95, 12, 1, "")
        {
            Keys = 7, Fingerprint = ManiaModSet.Empty.Fingerprint,
            Configuration = ManiaModConfigurationCodec.Capture(ManiaModSet.Empty),
            Ssr515 = [39, 39, 39, 39, 39, 39, 39, 39], Pattern = PatternSkill.Stream, Difficulty = 39,
            StarSystem = StarAlgorithm.Etterna
        };
        var entry = new
        {
            Key = "Etterna-v515-mines-Etterna-False-" + id,
            Value = new SongRating(new(39, 0, 0, 0, 0, 0) { Algorithm = StarAlgorithm.Etterna }, 12000) { Msd = old.Ssr515 }
        };
        File.WriteAllText(Path.Combine(directory, "stars-v2.jsonl"), JsonSerializer.Serialize(entry));
        var stars = new SongStars(index, new StarCache(directory), StarAlgorithm.Etterna, ManiaModSet.Empty, false, MinaCalc.TryRate);
        var chart = stars.AnalyzePreview(0, 0, default);
        Check(chart.Pattern.Msd!.SequenceEqual(jack) && chart.Difficulty.Stars == Math.Round(jack[0], 2), "old cache ignored");
        var library = new SongHistory(directory);
        library.Record(old);
        await library.FlushAsync();
        var query = new RatedSongQuery(index, stars);
        Check(query.Run("pattern=jack jack>=19 rate=1 acc>=95", 7, 0, 0, library, -1, 0, default)
            .Groups.Single().Charts.Single() == 0, "filter and best accuracy");
        var native = new RatingCalculator(MinaCalc.TryScore, MinaCalc.TryAggregate);
        Check(PlayerRating.Read([old], 7, native, default) == null, "old SSR excluded");
        var upgraded = PatternHistory.Resolve(library.All, index.Charts, StarAlgorithm.Etterna, MinaCalc.TryRate, default, native);
        Check(upgraded.Single().Ssr515!.SequenceEqual(Ssr(middle)) && upgraded.Single().Pattern == PatternSkill.Jack &&
            upgraded.Single().Difficulty == chart.Difficulty.Stars &&
            PlayerRating.Read(upgraded, 7, native, default)?.Skills[4].Peak == Ssr(middle)[5] &&
            new SongHistory(directory).All.Single().Ssr515![0] == 39, "read-only recovery and rating");
        var unrated = old with { Difficulty = 0, Ssr515 = null };
        var recovered = PatternHistory.Resolve([unrated], index.Charts, StarAlgorithm.Etterna, MinaCalc.TryRate, default, native);
        Check(recovered.Single().Difficulty == chart.Difficulty.Stars && recovered.Single().Pattern == PatternSkill.Jack,
            "previously unranked centre-only chart");
        Console.WriteLine("7K shared thumb, jack continuity, chords, mirror, filtering and legacy recovery passed");
    }
}
