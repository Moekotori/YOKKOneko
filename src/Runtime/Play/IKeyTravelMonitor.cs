namespace YokkoNeko.Runtime.Play;

// Measurements use hundredths of a millimetre. Negative values mean unknown,
// including when the last motion sample has expired. Zero is a valid depth.
public readonly record struct KeyTravelSample(int Depth, int Peak);
public readonly record struct SwitchSettings(int Actuation, int RtPress, int RtRelease);
public sealed record KeyTravelSettings(bool Master, bool Continuous, IReadOnlyList<SwitchSettings> Keys);

// One diagnostic panel, one selected key. No analogue data enters the round queue.
public interface IKeyTravelMonitor : IDisposable
{
    KeyTravelSettings? Settings { get; }
    KeyTravelSample Sample { get; }
    bool Failed { get; }
}
