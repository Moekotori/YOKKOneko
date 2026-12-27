namespace YokkoNeko.Core.Play;

// osu!mania's ScrollSpeed units. A legacy skin's default hit line is at 402 / 480.
// Moving the receptor changes the visible time range, not the speed in pixels.
public readonly record struct ManiaScroll
{
    public const double Default = 8;
    public const double Minimum = 1;
    public const double Maximum = 40;
    internal const double ReferenceTime = 11485;
    internal const double HitLine = 402;
    internal const double ReferenceHeight = 480;
    public const float DefaultHitFraction = (float)(HitLine / ReferenceHeight);

    // Keep full precision in the saved value. Changing units is a display-only operation.
    public ManiaScroll(double speed) => Speed = double.IsFinite(speed)
        ? Math.Clamp(speed, Minimum, Maximum) : Default;

    public double Speed { get; }
    public double TimeMs => ReferenceTime / Speed;
    // A chart millisecond is shorter at higher playback rates. Keep travel time
    // in real milliseconds unchanged for both the preview and the playfield.
    public double ChartWindowMs(double rate) => TimeMs * rate;
    public double PixelsPerMs(double height, double rate = 1) =>
        height * (HitLine / ReferenceHeight) / ChartWindowMs(rate);
}
