using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Mixed;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

static PlayChart Sample(int keys, bool holds, int gap)
{
    int[] chords = [3, 5, 6, 12, 10, 9];
    return new(keys, from i in Enumerable.Range(0, 720)
        let mask = keys == 4 ? chords[i % 6] : (1 << (i * 3 % 7)) | (1 << ((i * 3 + 1) % 7))
        from key in Enumerable.Range(0, keys)
        where (mask & (1 << key)) != 0
        let at = 1000 + i * gap
        select new Note(key, at, holds && i % 2 == 0 ? at + gap - 10 : at), overallDifficulty: 8);
}

using var engine = new MixedEstimator();
var dt = new ManiaModSet([ManiaModId.DoubleTime]);
var four = Sample(4, false, 128);
var seven = Sample(7, true, 70);
var mods = ManiaModSet.Empty;
// Reference results from unmodified MMA ecd544f, including ONNX Runtime.
// Deliberately supply unrelated radar values and a cached display star.
float[] radar = [37, 22, 20, 19, 15, 26, 37, 21];
var preview = PreviewAnalysis.Build(four, mods, 0, (_, _) => radar, default,
    known: new ChartDifficulty { Algorithm = StarAlgorithm.Osu, Stars = 42 }, estimator: engine);
Check(preview.Dan == default && preview.Pattern.Msd == radar && preview.Difficulty.Stars == 42,
    "the radar must be available before Mixed");
Check(preview.ResolveDan!(default) is { Reform: "5 mid/high", Numeric: 5.14, MixedRoute: "Azusa+Companella",
    LongNote: null } && preview.Pattern.Msd == radar, "4K rice / independent model MSD");
Check(engine.Estimate(four, dt, default) is { Reform: "Epsilon mid", Numeric: 15.01, MixedRoute: "XDC1" },
    "4K rate change");
Check(engine.Estimate(Sample(4, true, 110), mods, default) is { Reform: "9 mid/low", LongNote: "8 mid/high",
    Numeric: 8.72, MixedRoute: "Companella" }, "4K LN");
Check(engine.Estimate(Sample(7, false, 65), mods, default) is { Regular: "8 mid", LongNote: null,
    Numeric: 8.07, MixedRoute: "Polaris" }, "7K Regular");
Check(engine.Estimate(seven, mods, default) is { Regular: "7 high", LongNote: "8 low", Numeric: 7.38,
    MixedRoute: "Polaris" }, "7K LN");
Check(engine.Estimate(seven, dt, default) is { Regular: "> Stellium high", LongNote: "> Stellium high" },
    "7K upper bounds");
var off = PreviewAnalysis.Build(seven, new([ManiaModId.HoldOff]), 0, null, default,
    StarAlgorithm.Osu, estimator: engine);
Check(off.ResolveDan!(default) is { LongNote: null, MixedRoute: "Polaris" }, "Hold Off without radar");
var ramp = PreviewAnalysis.Build(four, new([ManiaModId.WindUp]), 0, null, default,
    StarAlgorithm.Osu, estimator: engine);
Check(ramp.ResolveDan!(default).MixedRoute != null, "ramp");
try
{
    engine.Estimate(four, mods, new CancellationToken(true));
    throw new Exception("cancel ignored");
}
catch (OperationCanceledException) { }
engine.ReleaseResources();
Check(engine.Estimate(four, mods, default).Numeric == 5.14, "resume after cancellation");
Console.WriteLine("Mixed 4K / 7K, rice, LN, rate, cancellation and radar isolation passed");
