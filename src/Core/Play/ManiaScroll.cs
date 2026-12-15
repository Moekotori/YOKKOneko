namespace YokkoNeko.Core.Play;

// osu!mania's ScrollSpeed units. A legacy skin's default hit line is at 402 / 480.
// Moving the receptor changes the visible time range, not the speed in pixels.
public readonly record struct ManiaScroll
{
    public const double Default = 8;
    public const double Minimum = 1;
    public const double Maximum = 40;
    public const double Step = 0.01;
    public const float DefaultHitFraction = 402f / 480;
    private const double ReferenceTime = 11485;
    // Etterna CMod advances 64 units per beat on a 480-high field at 100% zoom.
    private const double CModPerLevel = 402.0 * 60000 / (64 * ReferenceTime);

    // Keep full precision in the saved value. Changing units is a display-only operation.
    public ManiaScroll(double speed) => Speed = double.IsFinite(speed)
        ? Math.Clamp(speed, Minimum, Maximum) : Default;

    public double Speed { get; }
    public double TimeMs => ReferenceTime / Speed;
    public float PixelsPerMs(float height) => (float)(height * DefaultHitFraction / TimeMs);

    public double Display(bool cmod) => cmod
        ? Math.Round(Speed * CModPerLevel, MidpointRounding.AwayFromZero)
        : Math.Round(Speed, 2, MidpointRounding.AwayFromZero);

    public static ManiaScroll FromDisplay(double value, bool cmod)
    {
        if (!double.IsFinite(value)) return new(Default);
        if (!cmod) return new(Math.Round(value, 2, MidpointRounding.AwayFromZero));
        return new(Math.Round(value, MidpointRounding.AwayFromZero) / CModPerLevel);
    }
}
