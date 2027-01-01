using YokkoNeko.Core.Play;

internal static class ScrollScaleChecks
{
    public static void Run()
    {
        var scroll = new ManiaScroll(33);
        Check(Math.Abs(scroll.TimeMs - 11485d / 33) < 0.0001, "mania reference scroll time");
        Check(Math.Abs(scroll.PixelsPerMs(480) * scroll.TimeMs - 402) < 0.001, "legacy hit position");
        Check(new ManiaScroll(0).Speed == 1 && new ManiaScroll(41).Speed == 40 &&
            new ManiaScroll(29.58).Speed == 29.58 && new ManiaScroll(double.NaN).Speed == 8, "mania range");

        var units = ScrollScale.All.ToDictionary(x => x.Id);
        var mania = units["mania"];
        Check(mania.FromRail(34.64, false).Speed == 35 && mania.FromValue(34.64).Speed == 34.64 &&
            mania.FromRail(34.64, true).Speed == 34.64, "Mania fine switch");
        Check(mania.Nudge(new(34.64), -1, false).Speed == 34 && mania.Nudge(new(34.64), 1, false).Speed == 35,
            "first regular nudge after restoring a fractional speed");
        var etterna = units["cmod"];
        Check(Math.Round(etterna.Value(scroll)) == 1083 && mania.Value(scroll) == 33, "display-only unit change");
        Check(Math.Abs(etterna.FromValue(600).PixelsPerMs(480) - 0.64) < 1e-6, "C600 at 100% zoom");
        Check(Math.Abs(etterna.Value(etterna.FromValue(605)) - 605) < 1e-9, "CMod exact entry");
        Check(Math.Abs(units["quaver"].FromValue(32.5).PixelsPerMs(1080) - 32.5 / 20 * 1920 / 1366) < 1e-6,
            "Quaver reference width");
        Check(units["interlude"].FromValue(200).PixelsPerMs(1080) == 2, "Interlude percent");
        Check(units["bms"].FromValue(450) == units["iidx"].FromValue(270), "450 ms = GN270");

        foreach (double speed in new[] { 1, 8.01, 25.52222222222222, 34.64, 39.999, 40 })
        {
            var original = new ManiaScroll(speed);
            foreach (var source in units.Values)
            foreach (var target in units.Values)
            {
                var converted = source.FromValue(source.Value(original));
                var restored = target.FromValue(target.Value(converted));
                Check(Math.Abs(restored.TimeMs - original.TimeMs) < 1e-8, source.Id + " to " + target.Id);
                foreach (double rate in new[] { .1, .75, 1, 1.5, 3 })
                    Check(Math.Abs(restored.PixelsPerMs(1440, rate) * original.ChartWindowMs(rate) - 1206) < 1e-8,
                        "preview and playfield travel at " + rate);
            }
        }
        foreach (var unit in units.Values)
        {
            foreach (bool fine in new[] { false, true })
            {
                var slow = unit.FromRail(1, fine);
                var fast = unit.FromRail(40, fine);
                Check(slow.Speed == 1 && fast.Speed == 40 && unit.Nudge(slow, -1, fine) == slow &&
                    unit.Nudge(fast, 1, fine) == fast, unit.Id + " bounds");
                var current = slow;
                while (current != fast)
                {
                    var next = unit.Nudge(current, 1, fine);
                    Check(next.Speed > current.Speed && unit.Nudge(next, -1, fine) == current, unit.Id + " direction");
                    Check(Math.Abs(unit.FromValue(unit.Value(next)).Speed - next.Speed) < 1e-10, unit.Id + " persisted tick");
                    current = next;
                }
            }
        }
        Console.WriteLine("Scroll scales: all steps and endpoints passed");
    }

    private static void Check(bool pass, string label)
    {
        if (!pass) throw new Exception(label);
    }
}
