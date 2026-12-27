using System.Globalization;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Legacy .osu files store timing, scroll effects and samples on the same rows.
// Within a block at one timestamp the first red line supplies the beat. The
// last green line overrides velocity and samples, even when listed first.
internal sealed class OsuTiming(bool detailed)
{
    private readonly record struct Row(TimingChange Point, double Velocity, bool Kiai);
    private readonly List<Row> rows = [];
    private readonly List<TimingChange> beats = [];
    private bool ordered = true, prepared, blockEnded;
    private int count;

    public double? InitialBpm => beats.Count == 0 ? null : 60000 / beats[0].Period;

    public void Add(ReadOnlySpan<char> text, int offset)
    {
        Span<Range> parts = stackalloc Range[9];
        int n = text.Split(parts, ',');
        if (n < 2 || ++count > 250_000) throw new InvalidDataException("issue.osu.timing");
        bool red = n < 7 || text[parts[6]].Trim().StartsWith("1");
        // The legacy decoder discards a row outside its numeric parse range.
        // Clamping a sentinel like 1e53 to a 60000 ms beat creates a false stop.
        if (!double.TryParse(text[parts[0]], NumberStyles.Float, CultureInfo.InvariantCulture, out double at) ||
            !double.IsFinite(at) || Math.Abs(at) > int.MaxValue ||
            !double.TryParse(text[parts[1]], NumberStyles.Float, CultureInfo.InvariantCulture, out double raw) ||
            Math.Abs(raw) > int.MaxValue || red && double.IsNaN(raw)) return;
        at += offset;
        if (!red && !detailed)
        {
            // Scans omit inherited controls, but a different timestamp still
            // separates two red blocks which would otherwise be merged.
            if (rows.Count > 0 && rows[^1].Point.At != at) blockEnded = true;
            return;
        }
        // An inherited NaN disables slider ticks and restores normal scroll speed.
        double speed = raw < 0 ? Math.Clamp(-100 / raw, .01, 10) : 1;
        int meter = n > 2 && int.TryParse(text[parts[2]], out int m) && m > 0 ? m : 4;
        byte bank = n > 3 && byte.TryParse(text[parts[3]], out byte b) ? b : (byte)0;
        int index = n > 4 && int.TryParse(text[parts[4]], out int s) ? s : 0;
        byte volume = n > 5 && byte.TryParse(text[parts[5]], out byte v) && v <= 100 ? v : (byte)100;
        int flags = n > 7 && int.TryParse(text[parts[7]], out int f) ? f : 0;
        var point = new TimingChange(at, red ? Math.Clamp(raw, 6, 60000) : raw < 0 ? raw : -100)
        {
            Meter = meter, OmitFirstBar = (flags & 8) != 0, SampleSet = bank, SampleIndex = index, Volume = volume
        };
        var row = new Row(point, speed, (flags & 1) != 0);
        if (!blockEnded && rows.Count > 0 && rows[^1].Point.At == at)
        {
            var previous = rows[^1];
            if (!red) rows[^1] = WithEffect(previous.Point, row);
            else if (previous.Point.Period < 0) rows[^1] = WithEffect(point, previous);
        }
        else
        {
            if (rows.Count > 0 && rows[^1].Point.At >= at) ordered = false;
            rows.Add(row);
        }
        blockEnded = prepared = false;
    }

    private static Row WithEffect(TimingChange beat, Row effect) => beat.Period < 0 ? effect : effect with
    {
        Point = beat with
        {
            SampleSet = effect.Point.SampleSet, SampleIndex = effect.Point.SampleIndex, Volume = effect.Point.Volume
        }
    };

    public void Prepare()
    {
        if (prepared) return;
        if (!ordered)
        {
            var sorted = rows.OrderBy(r => r.Point.At).ToArray();
            rows.Clear();
            // A later block at a previously visited timestamp replaces the
            // earlier controls. Do not merge it as if it were adjacent in file.
            foreach (var row in sorted)
            {
                if (rows.Count == 0 || rows[^1].Point.At != row.Point.At) rows.Add(row);
                else rows[^1] = row.Point.Period > 0 ? row : WithEffect(rows[^1].Point, row);
            }
            ordered = true;
        }
        beats.Clear();
        foreach (var row in rows)
            if (row.Point.Period > 0) beats.Add(row.Point);
        prepared = true;
    }

    // osu!mania weights the first section from zero. A following timing point
    // still closes the preceding section even when it is past the last release.
    public double CommonPeriod(double end)
    {
        if (beats.Count == 0) return 1000;
        if (beats.Count == 1) return beats[0].Period;
        var totals = new Dictionary<double, double>();
        double min = double.PositiveInfinity, max = 0;
        for (int i = 0; i < beats.Count; i++)
        {
            var beat = beats[i];
            min = Math.Min(min, beat.Period);
            max = Math.Max(max, beat.Period);
            double key = Math.Round(beat.Period * 1000) / 1000;
            double stop = i + 1 == beats.Count ? end : beats[i + 1].At;
            double duration = beat.At > end ? 0 : stop - (i == 0 ? 0 : beat.At);
            totals[key] = totals.GetValueOrDefault(key) + duration;
        }
        return Math.Clamp(totals.MaxBy(p => p.Value).Key, min, max);
    }

    public ChartTiming Build(double start, double end, double common, byte defaultSet, double sliderMultiplier,
        CancellationToken token)
    {
        var changes = new TimingChange[rows.Count];
        var moves = new List<ScrollChange>();
        double period = 1000, previous = 1;
        bool kiai = false;
        for (int i = 0; i < rows.Count; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            var (p, speed, highlight) = rows[i];
            changes[i] = p.SampleSet is >= 1 and <= 3 ? p : p with { SampleSet = defaultSet };
            if (p.At > end) continue;
            if (p.Period > 0) period = p.Period;
            else if (speed == previous && kiai == highlight) continue;
            // Only inherited SV is clamped. BPM scaling can make the combined
            // multiplier far larger or smaller than the inherited range.
            moves.Add(new(p.At, speed * common / period));
            previous = speed;
            kiai = highlight;
        }
        // The first effective multiplier also controls the approach before it.
        double initial = moves.Count == 0 ? sliderMultiplier : moves[0].Velocity;
        return new ChartTiming(changes, [new ScrollTrack(initial, moves)], Bars(start, end, token));
    }

    private double[]? Bars(double start, double end, CancellationToken token)
    {
        const int maxBars = 250_000;
        var bars = new List<double>();
        double first = Math.Min(0, start);
        for (int i = 0; i < beats.Count; i++)
        {
            var p = beats[i];
            if (p.At > end) break;
            double step = p.Period * p.Meter;
            double at = p.At;
            if (at < first) at += Math.Ceiling((first - at) / step) * step;
            if (p.OmitFirstBar) at += step;
            double limit = Math.Min(i + 1 < beats.Count ? beats[i + 1].At : double.PositiveInfinity, end + 1 + step);
            // Use ChartTiming.NextBar's bounded visible-window path for sparse
            // multi-day maps instead of materialising every empty measure.
            if (limit - at >= (maxBars - bars.Count) * step) return null;
            // A bar ending exactly on a new red line survives even if that
            // line omits its own first bar. Coalesce identical drawing times.
            for (; at <= limit + 1e-7 && at <= end + step + 1; at += step)
            {
                if ((bars.Count & 1023) == 0) token.ThrowIfCancellationRequested();
                if (bars.Count == maxBars) return null;
                double rounded = Math.Round(at, MidpointRounding.AwayFromZero);
                if (Math.Abs(at - rounded) < 1e-7) at = rounded;
                if (bars.Count == 0 || at > bars[^1]) bars.Add(at);
            }
        }
        return bars.ToArray();
    }

    private TimingChange BeatAt(double ms)
    {
        if (beats.Count == 0) return new(0, 1000);
        int lo = 0, hi = beats.Count;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (beats[mid].At <= ms) lo = mid;
            else hi = mid;
        }
        return beats[lo];
    }

    public byte Color(double ms)
    {
        if (beats.Count == 0) return 0;
        var beat = BeatAt(ms);
        return NoteSummary.Color((ms - beat.At) / beat.Period);
    }

    public double SliderPeriod(double ms)
    {
        Prepare();
        int lo = 0, hi = rows.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (rows[mid].Point.At <= ms) lo = mid + 1;
            else hi = mid;
        }
        // Slider duration uses the difficulty control, whose lower bound is 0.1.
        double speed = lo == 0 ? 1 : Math.Max(.1, rows[lo - 1].Velocity);
        return BeatAt(ms).Period / speed;
    }
}
