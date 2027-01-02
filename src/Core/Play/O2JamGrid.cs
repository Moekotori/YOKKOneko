namespace YokkoNeko.Core.Play;

// 192 subdivisions in a four-beat measure. Integrate only tempo changes,
// independently of scroll, draw frames and the note's on-screen position.
internal sealed class O2JamGrid
{
    private const int Cool = 6, Good = 18, Bad = 25, ReleaseBad = 24;
    private readonly record struct Section(double Ms, double Tick, double TickMs);
    private readonly Section[] sections;
    private readonly double scale;

    internal O2JamGrid(ChartTiming timing, double scale)
    {
        this.scale = scale;
        var changes = timing.TempoChanges;
        sections = new Section[Math.Max(1, changes.Length)];
        var last = sections[0] = new(0, 0, timing.PeriodAt(0) / 48);
        for (int i = 0; i < changes.Length; i++)
        {
            var change = changes[i];
            double tick = last.Tick + (change.At - last.Ms) / last.TickMs;
            last = sections[i] = new(change.At, tick, Math.Clamp(change.Period, 1, 60000) / 48);
        }
    }

    internal static HitWindows Uniform(double bpm, double factor, bool release = false) =>
        new HitWindows(new(Cool * 1250d / bpm), new(Good * 1250d / bpm),
            new((release ? ReleaseBad : Bad) * 1250d / bpm)).Scale(factor);

    internal HitWindows At(in Note note, bool release)
    {
        double time = release ? note.SourceEndMs : note.SourceStartMs;
        int target = release ? note.EndMs : note.StartMs;
        // Express the exact beat boundaries relative to the integer target shared
        // by HitWindows and the deadline queue. Do not round a BPM transition.
        double fraction = time - target;
        int lo = 0, hi = sections.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (sections[mid].Ms <= time) lo = mid;
            else hi = mid;
        }
        var section = sections[lo];
        double tick = section.Tick + (time - section.Ms) / section.TickMs;
        int outer = release ? ReleaseBad : Bad;
        if ((lo == 0 || tick - outer * scale >= section.Tick) &&
            (lo + 1 == sections.Length || tick + outer * scale <= sections[lo + 1].Tick))
        {
            double unit = scale * section.TickMs;
            HitWindow Symmetric(int width) => new(width * unit - fraction, width * unit + fraction);
            return new(Symmetric(Cool), Symmetric(Good), Symmetric(outer));
        }
        // Near a tempo change the two sides can span different numbers of ms.
        HitWindow Window(int width) => new(target - TimeAt(tick - scale * width), TimeAt(tick + scale * width) - target);
        return new(Window(Cool), Window(Good), Window(outer));
    }

    private double TimeAt(double tick)
    {
        int lo = 0, hi = sections.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (sections[mid].Tick <= tick) lo = mid;
            else hi = mid;
        }
        var s = sections[lo];
        return s.Ms + (tick - s.Tick) * s.TickMs;
    }
}
