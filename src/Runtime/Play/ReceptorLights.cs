using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One atomic sample across every lane, even if a release races the draw.
// Low bits are held keys, high bits remember taps until sampled. Only the
// judgement writer changes keys. The renderer never reads the input queue.
internal sealed class ReceptorLights
{
    private const int Width = PlayChart.MaxLanes;
    private const long Held = (1L << Width) - 1;
    private long state;

    public void Change(int bit, bool down)
    {
        if (down) Interlocked.Or(ref state, (long)bit | ((long)bit << Width));
        else Interlocked.And(ref state, ~(long)bit);
    }

    public (int Down, int Presses) Read(bool consume)
    {
        long sample = Volatile.Read(ref state);
        if (consume && (sample & ~Held) != 0)
            sample = Interlocked.And(ref state, Held);
        return ((int)(sample & Held), (int)(sample >>> Width));
    }
}
