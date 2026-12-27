using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

internal static class DanChecks
{
    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new Exception("Dan estimate: " + reason);
    }

    public static void Run()
    {
        var holds = new PlayChart(4, Enumerable.Range(0, 320).Select(i => new Note(i % 4, i * 80, i * 80 + 215)));
        var taps = new PlayChart(4, Enumerable.Range(0, 320).Select(i => new Note(i % 4, i * 80, i * 80)));
        static float[] Msd(PatternRows rows, CancellationToken _) =>
            [22.58f * rows.Rate, 17.78f, 21.13f, 21.07f, 21.37f, 13.54f, 16.58f, 22.35f];
        static DanEstimate Analyze(PlayChart chart, ManiaModSet? mods = null, StarAlgorithm algorithm = StarAlgorithm.Sunny,
            ChartDifficulty? known = null) => PreviewAnalysis.Build(chart, mods ?? ManiaModSet.Empty, 0, Msd,
                default, algorithm, known).Dan;

        var normal = Analyze(holds);
        Check(normal is { Reform: "6", LongNote: not null }, "both 4K scales");
        Check(Analyze(holds, algorithm: StarAlgorithm.Neko) == normal, "independent of displayed star scale");
        Check(Analyze(holds, known: new ChartDifficulty { Stars = 6.48, Algorithm = StarAlgorithm.Sunny })
            == new DanEstimate("6", "10"), "reuses the selected Sunny rating");
        Check(Analyze(taps) == new DanEstimate("6", null) &&
            Analyze(holds, new([ManiaModId.HoldOff])) == Analyze(taps), "no LN estimate after Hold Off");
        static PlayChart Mixed(int count, int held) => new(4, Enumerable.Range(0, count)
            .Select(i => new Note(i % 4, i * 80, i * 80 + (i < held ? 215 : 0))));
        Check(Analyze(Mixed(40, 8)).LongNote != null && Analyze(Mixed(41, 8)).LongNote == null &&
            Analyze(Mixed(32, 7)).LongNote == null, "LN requires eight holds and at least 20% of heads");
        Check(Analyze(holds, new([ManiaModId.DoubleTime])).Reform == "Epsilon", "rate follows transformed rows");
        Check(PreviewAnalysis.Build(holds, ManiaModSet.Empty, 0, null, default).Dan == default, "4K requires MSD");
        Console.WriteLine("4K Reform / LN estimates, rate, switching star scales and fallback passed");

        static PlayChart Seven(int interval, int held = 0, int count = 640) => new(7,
            Enumerable.Range(0, count).Select(i => new Note(i % 7, i * interval, i * interval + (i < held ? 145 : 0))));
        var seven = Seven(45, 640);
        var regular = Analyze(Seven(45));
        var both = Analyze(seven);
        var faster = Analyze(seven, new([ManiaModId.DoubleTime]));
        Check(both is { Regular: "0", LongNote: "8", Reform: null } &&
            regular == both with { LongNote = null } && Analyze(seven, new([ManiaModId.HoldOff])) == regular,
            "7K Regular uses heads, LN requires holds");
        Check(faster is { Regular: "6", LongNote: "10" }, "7K rate affects both scales");
        Check(Analyze(Seven(35)).Regular == "3–4" && Analyze(Seven(15)).Regular == "Stellium+",
            "near-tied 7K courses and upper limit");
        Check(Analyze(seven, algorithm: StarAlgorithm.Osu) == both &&
            Analyze(seven, known: new ChartDifficulty { Algorithm = StarAlgorithm.Neko, Stars = 99 }) == both &&
            PreviewAnalysis.Build(seven, ManiaModSet.Empty, 0, null, default, StarAlgorithm.Neko).Dan == both,
            "7K independent of star display, cached rating and native library");
        Check(Analyze(Seven(45, 8, 40)).LongNote != null && Analyze(Seven(45, 8, 41)).LongNote == null &&
            Analyze(Seven(45, 7, 32)).LongNote == null && Analyze(Seven(45, 0, 7)) == default,
            "7K LN thresholds and short chart");
        var centre = new PlayChart(7, Enumerable.Range(0, 640).Select(i => new Note(3, i * 45, i * 45)));
        var fallback = PreviewAnalysis.Build(centre, ManiaModSet.Empty, 0, null, default, StarAlgorithm.Neko);
        Check(fallback.Pattern.Msd == null && fallback.Dan.Regular != null && fallback.Dan.Regular != regular.Regular,
            "7K centre-only rows are scored without MSD");
        var five = new PlayChart(7, Enumerable.Range(0, 100).Select(i => new Note(1 + i % 5, i * 45, i * 45)),
            bms: new(5, false));
        Check(Analyze(five) == default, "5K BMS displayed on seven lanes has no 7K dan");
        var stacked = new PlayChart(7, Enumerable.Range(0, 640).SelectMany(i => new Note[] {
            new(i % 7, i * 45, i * 45), new(i % 7, i * 45, i * 45 + 145),
            new((i + 1) % 7, i * 45, i * 45) { Kind = NoteKind.Lift }
        }), allowStacks: true);
        Check(Analyze(stacked) == both, "7K ignores lifts and counts the longest tail on a shared head");
        var scratch = new PlayChart(8, Enumerable.Range(0, 32).SelectMany(i => new Note[] {
            new(1 + i % 7, i * 45, i * 45 + (i < 7 ? 145 : 0)), new(0, i * 45, i * 45 + 30)
        }), bms: new(7, true));
        Check(Analyze(scratch) == Analyze(Seven(45, 7, 32)), "manual scratch holds do not qualify for 7K LN");
        Console.WriteLine("7K Regular / LN estimates, rate, Hold Off, centre and fallback passed");
    }
}
