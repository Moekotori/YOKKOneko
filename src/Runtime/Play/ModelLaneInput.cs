using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One owner on the judgement thread. The audio clock drives edges, including
// several in a single slow frame. Pause keeps held keys, retry starts clean.
internal sealed class ModelLaneInput(PlayInput[] edges)
{
    private int next;
    internal int Held { get; private set; }

    internal void Reset() => next = Held = 0;

    internal bool TryTake(double until, out PlayInput edge)
    {
        if (next >= edges.Length || edges[next].TimeMs > until)
        {
            edge = default;
            return false;
        }
        edge = edges[next++];
        int bit = 1 << edge.Lane;
        Held = edge.Down ? Held | bit : Held & ~bit;
        return true;
    }
}
