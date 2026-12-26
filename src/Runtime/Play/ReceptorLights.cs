using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One atomic sample across every lane, even if a release races the draw.
// Low bits are held keys, high bits remember taps until sampled. Only the
// judgement writer changes keys. The renderer never reads the input queue.
internal sealed class ReceptorLights
{
    private const int Width = PlayChart.MaxLanes;
    private const int Held = (1 << Width) - 1;
    private int state;

    public void Change(int bit, bool down)
    {
        if (down) Interlocked.Or(ref state, bit | (bit << Width));
        else Interlocked.And(ref state, ~bit);
    }

    public (int Down, int Presses) Read(bool consume)
    {
        int sample = Volatile.Read(ref state);
        if (consume && (sample & ~Held) != 0)
            sample = Interlocked.And(ref state, Held);
        return (sample & Held, sample >>> Width);
    }
}
