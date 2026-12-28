namespace YokkoNeko.Runtime.Audio;

// Optional one-shot effect on the final mix. The owner still has to stop
// the transport, and must not use its clock for any further judgement.
public interface IAudioBrake
{
    bool TryBrake(int milliseconds);
}
