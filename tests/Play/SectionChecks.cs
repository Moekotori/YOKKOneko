using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Difficulty;

internal static class SectionChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Section study: " + label);
    }

    public static void Run(bool native)
    {
        var chart = new PlayChart(7, [
            new(0, 1000, 1000), new(3, 1000, 1000), new(3, 1230, 1230),
            new(6, 1250, 1750), new(6, 1400, 1900), new(3, 1500, 2500),
            new(1, 1700, 1700) { Kind = NoteKind.Mine }, new(5, 1800, 1800) { Kind = NoteKind.Lift }
        ], allowStacks: true);
        var s = SectionStudy.Build(chart, ManiaModSet.Empty);
        Check(s is { OriginMs: 1000, StepMs: 500, Bins: 4, Pressure: null } &&
            s.Heads.Left[0] == 2 && s.Heads.Middle[0] == 4 && s.Heads.Right[0] == 4,
            "physical hands exclude middle, mine and lift");
        Check(s.Chords.Middle[0] == 2 && s.Repeats.Middle is [2, 0, 0, 0] &&
            s.Held.Middle is [0, 1, 1, 0] && s.Releases.Middle[3] == 2, "chord, 230 ms repeat and hold");
        Check(s.Held.Right[0] == .5f && Math.Abs(s.Held.Right[1] - .8f) < 1e-5 && s.Releases.Right[1] == 6,
            "overlapping lane occupancy and releases");
        var speed = new ModSelection();
        speed.SetExactRate(1.25);
        var fast = SectionStudy.Build(chart, speed.Active);
        Check(fast.StepMs == 625 && fast.Repeats.Middle[0] == 4 && fast.Heads.Middle[0] == 6,
            "rate applied once to time and jack intervals");
        var sparse = SectionStudy.Build(new(4, [new(0, 0, 0), new(1, 10000000, 10000000)]), ManiaModSet.Empty);
        Check(sparse.Bins <= 4096 && sparse.Heads.Middle.Length == 0 && sparse.Heads.Left[^1] > 0, "bounded 4K");
        Check(SectionStudy.Build(chart, ManiaModSet.Empty.With(ManiaModId.WindUp, true),
            (_, _) => throw new Exception("rate ramp sent to native")) is { Unscaled: true, Pressure: null }, "ramp labelling");
        if (native) Native();
        Console.WriteLine("Section loads, tempo, LN union, bounds" + (native ? ", native hand and mirror" : "") + " passed");
    }

    private static void Native()
    {
        SectionStudy Read(int keys, bool mirror)
        {
            int[] masks = keys == 7 ? [9, 11, 8, 18, 7, 40, 12, 69] : [3, 1, 2, 5, 1, 7, 1, 8];
            var chart = new PlayChart(keys,
                from row in Enumerable.Range(0, 192)
                from lane in Enumerable.Range(0, keys)
                where (masks[row % masks.Length] & (1 << lane)) != 0
                select new Note(mirror ? keys - lane - 1 : lane, 777 + row * 110, 777 + row * 110));
            return SectionStudy.Build(chart, ManiaModSet.Empty, MinaCalc.TryPressure);
        }
        var a = Read(7, false);
        var b = Read(7, true);
        Check(a.Pressure != null && b.Pressure != null && a.Heads.Middle.SequenceEqual(b.Heads.Middle), "real 7K");
        for (int k = 0; k < 8; k++)
        {
            var x = a.Pressure!.Axes[k];
            var y = b.Pressure!.Axes[k];
            Check(x.Left.SequenceEqual(y.Right) && x.Right.SequenceEqual(y.Left) &&
                x.Left.All(float.IsFinite) && x.Right.All(float.IsFinite), "unmirror calculated hands " + k);
        }
        var axes = a.Pressure!.Axes;
        Check(axes[0].Left.Max() > 0 && !axes[0].Left.SequenceEqual(axes[0].Right) &&
            axes[(int)PatternSkill.Jack].Left.Max() > 0 && axes[(int)PatternSkill.Stamina].Right.Max() > 0,
            "distinct hand curves, jack and stamina");
        var four = Read(4, false);
        Check(four.Pressure!.Axes[0].Right.Length == four.Bins && four.Pressure.Axes[0].Right.Max() > 0,
            "native 4K pressure");
    }
}
