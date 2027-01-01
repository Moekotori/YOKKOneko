using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Runtime.Broadcast;

// A single game-thread publisher, one mailbox and one shared reader slot.
// The publisher never waits. Readers copy value data under a reader-only
// lock, then release it before formatting JSON or writing to the network.
public sealed class LiveFeed
{
    private const int Fresh = 4;
    private readonly LiveSnapshot[] slots = new LiveSnapshot[3];
    private readonly object readers = new();
    private int write, mailbox = 1, read = 2, latest = 1;
    private int generation;
    private long sequence;
    private LiveSong? song;

    public void Begin(LiveSong metadata)
    {
        generation++;
        song = metadata;
    }

    public void Publish(string state, PlayFrame? frame = null)
    {
        ref var next = ref slots[write];
        if (frame == null) next = default;
        else next.Capture(frame);
        next.Song = frame == null ? null : song;
        Commit(state);
    }

    // Stopping the audio confirms whether a course pause was permitted.
    // The last published slot remains read-only until the next commit.
    public void ConfirmPause(bool disqualified)
    {
        ref readonly var last = ref slots[latest];
        if (last.State != "paused") { Publish("paused"); return; }
        if (!disqualified || last.Target.Invalid || last.Target.Source != TargetSource.Dan) return;
        slots[write] = last;
        slots[write].Target = last.Target with { Invalid = true };
        Commit("paused");
    }

    private void Commit(string state)
    {
        ref var next = ref slots[write];
        next.Generation = generation;
        next.Sequence = ++sequence;
        next.State = state;
        latest = write;
        write = Interlocked.Exchange(ref mailbox, write | Fresh) & ~Fresh;
    }

    public LiveSnapshot Read()
    {
        lock (readers)
        {
            if ((Volatile.Read(ref mailbox) & Fresh) != 0)
                read = Interlocked.Exchange(ref mailbox, read) & ~Fresh;
            return slots[read];
        }
    }
}
