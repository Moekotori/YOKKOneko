using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Skins;

// The scene submits one snapshot per frame. The worker coalesces pending requests
// and never holds the exchange lock during Lua execution or sleep.
public sealed class ActorPlayback : IDisposable
{
    private readonly AutoResetEvent wake = new(false);
    private readonly object exchange = new();
    private readonly ActorOverride[] front, published, staging;
    private ActorClock latest;
    private bool stopped, ready;
    private int version;

    public ActorPlayback(int slots, Func<Action<ActorClock, ActorOverride[]>> create)
    {
        if (slots is < 1 or > 128) throw new InvalidDataException("issue.skin.scripts");
        front = new ActorOverride[slots];
        published = new ActorOverride[slots];
        staging = new ActorOverride[slots];
        new Thread(() => Work(create)) { IsBackground = true, Name = "NoteSkin Lua" }.Start();
    }

    public void Submit(ActorClock clock)
    {
        if (!Monitor.TryEnter(exchange)) return;
        try
        {
            if (stopped) return;
            if (clock.Seconds < latest.Seconds)
            {
                Array.Clear(front);
                ready = false;
                version++;
            }
            if (ready) published.CopyTo(front, 0);
            if (clock == latest && ready) return;
            latest = clock;
            wake.Set();
        }
        finally { Monitor.Exit(exchange); }
    }

    public void Apply(int slot, ref ActorPose pose)
    {
        if ((uint)slot < front.Length) front[slot].Apply(ref pose);
    }

    private void Work(Func<Action<ActorClock, ActorOverride[]>> create)
    {
        try
        {
            var update = create();
            long due = 0;
            while (wake.WaitOne())
            {
                int delay = (int)(due - Environment.TickCount64);
                if (delay is > 0 and <= 17) Thread.Sleep(delay);
                ActorClock request;
                int revision;
                lock (exchange)
                {
                    if (stopped) return;
                    request = latest;
                    revision = version;
                }
                due = Environment.TickCount64 + 16;
                update(request, staging);
                lock (exchange)
                {
                    if (stopped) return;
                    if (version != revision) continue;
                    staging.CopyTo(published, 0);
                    ready = true;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Invalid imported scripts can only disable their own presentation layer.
            System.Diagnostics.Trace.TraceWarning("NoteSkin callback disabled: {0}", ex.Message);
        }
        finally
        {
            lock (exchange) stopped = true;
            wake.Dispose();
        }
    }

    public void Dispose()
    {
        lock (exchange)
        {
            if (stopped) return;
            stopped = true;
            wake.Set();
        }
    }
}
