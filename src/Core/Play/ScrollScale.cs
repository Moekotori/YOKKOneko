namespace YokkoNeko.Core.Play;

// A scale expresses the same travel speed as either a velocity or a visible duration.
public sealed class ScrollScale
{
    private static readonly ManiaScroll One = new(1);

    public static IReadOnlyList<ScrollScale> All { get; } = Array.AsReadOnly<ScrollScale>(
    [
        new("mania", 1, 1, 0.01),
        new("cmod", One.PixelsPerMs(480) * 60000 / 64, 10),
        // Quaver uses speed / 20 at a reference width of 1366, scaled to 1920.
        new("quaver", One.PixelsPerMs(1080) * 20 * 1366 / 1920, 1, 0.1),
        new("interlude", One.PixelsPerMs(1080) * 100, 5),
        new("bms", One.TimeMs, 10, duration: true),
        new("iidx", One.TimeMs * 0.6, 5, duration: true),
    ]);

    private readonly double factor;
    private readonly bool duration;

    private ScrollScale(string id, double factor, int step, double fineStep = 1, bool duration = false)
    {
        Id = id;
        this.factor = factor;
        this.duration = duration;
        Step = step;
        FineStep = fineStep;
    }

    public string Id { get; }
    public int Step { get; }
    public double FineStep { get; }

    // Never pass a converted value through a tick or a formatted string.
    public double Value(ManiaScroll speed) => duration ? factor / speed.Speed : factor * speed.Speed;

    public ManiaScroll FromValue(double value)
    {
        if (!double.IsFinite(value)) return new(ManiaScroll.Default);
        if (value <= 0) return new(duration ? ManiaScroll.Maximum : ManiaScroll.Minimum);
        return new(duration ? factor / value : value / factor);
    }

    // Keep the rail linear in pixels/ms even for reciprocal scales (BMS and IIDX).
    public ManiaScroll FromRail(double speed, bool fine)
    {
        var scroll = new ManiaScroll(speed);
        if (scroll.Speed is ManiaScroll.Minimum or ManiaScroll.Maximum) return scroll;
        double step = fine ? FineStep : Step;
        return FromValue(Math.Round(Value(scroll) / step, MidpointRounding.AwayFromZero) * step);
    }

    public ManiaScroll Nudge(ManiaScroll speed, int direction, bool fine)
    {
        if (direction == 0) return speed;
        int sign = Math.Sign(direction) * (duration ? -1 : 1);
        double step = fine ? FineStep : Step;
        // Remove floating point noise at a tick without rounding a converted
        // speed to its displayed value before choosing the next tick.
        double position = Math.Round(Value(speed) / step, 10);
        double tick = sign > 0 ? Math.Floor(position) + 1 : Math.Ceiling(position) - 1;
        return FromValue(tick * step);
    }
}
