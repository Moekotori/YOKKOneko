namespace YokkoNeko.Library.Selection;

// One bulk query per catalog. Foreground previews and round preparation never
// enter this queue. Keep the pool available for those and for audio loading.
internal sealed class RatingBatch
{
    private readonly SemaphoreSlim active = new(1, 1);
    private long resumeAt;

    internal void Defer() => Volatile.Write(ref resumeAt, Environment.TickCount64 + 220);

    internal void Run(int count, int limit, Action<int> resolve, Action<int>? report, int interval,
        CancellationToken token)
    {
        if (count == 0) return;
        int workers = OperatingSystem.IsWindows() && count >= 16
            ? Math.Clamp(Environment.ProcessorCount / 2, 1, limit) : 1;
        var publishing = new object();
        int next = -1, done = 0;
        long last = Environment.TickCount64;
        void Work()
        {
            if (workers > 1) Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            while (Volatile.Read(ref next) < count - 1)
            {
                token.ThrowIfCancellationRequested();
                long wait = Volatile.Read(ref resumeAt) - Environment.TickCount64;
                if (count >= 16 && wait > 0)
                {
                    token.WaitHandle.WaitOne((int)wait);
                    continue;
                }
                int i = Interlocked.Increment(ref next);
                if (i >= count) return;
                resolve(i);
                int completed = Interlocked.Increment(ref done);
                if (report == null || completed == count || Environment.TickCount64 - Volatile.Read(ref last) < interval)
                    continue;
                // Only one worker projects pages. A slow sort must not queue
                // more redraws, and all callbacks finish before the final page.
                if (!Monitor.TryEnter(publishing)) continue;
                try
                {
                    if (Environment.TickCount64 - last < interval) continue;
                    int progress = Volatile.Read(ref done);
                    if (progress < count && !token.IsCancellationRequested) report(progress);
                    Volatile.Write(ref last, Environment.TickCount64);
                }
                finally { Monitor.Exit(publishing); }
            }
        }

        active.Wait(token);
        try
        {
            if (workers == 1) Work();
            else
            {
                var jobs = new Task[workers];
                for (int i = 0; i < jobs.Length; ++i)
                    jobs[i] = Task.Factory.StartNew(Work, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                Task.WhenAll(jobs).GetAwaiter().GetResult();
            }
        }
        finally { active.Release(); }
        token.ThrowIfCancellationRequested();
    }
}
