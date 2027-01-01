using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

internal static class QueueChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Queue: " + message);
    }

    public static async Task Run(IChartFeed feed, ChartOffer osu)
    {
        var store = new ControlledStore();
        var queue = new DownloadQueue(new ChartDownloads(feed, store));
        var first = osu.SelectDifficulty(1);
        var second = osu with { SetId = 104 };
        var third = osu with { SetId = 105 };
        var finished = new List<DownloadJob>();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Saved += (job, _) => finished.Add(job);
        queue.Changed += () =>
        {
            if (!queue.Jobs.Any(job => job.Problem.Length == 0)) idle.TrySetResult();
        };
        var timeout = TimeSpan.FromSeconds(3);
        Check(queue.Enqueue(first, "Mino") && !queue.Enqueue(osu.SelectDifficulty(0), "Sayobot"), "deduplicate a set");
        Check(queue.Enqueue(second, "Sayobot") && queue.Enqueue(third, ""), "enqueue");
        queue.Remove(second.PackageKey);
        Check(queue.Jobs.Select(j => j.Key).SequenceEqual([first.PackageKey, third.PackageKey]), "remove waiting job");
        Check((osu with { Format = ChartFormat.Quaver }).PackageKey != osu.PackageKey, "IDs are scoped by game");
        store.Gate.SetException(new DownloadException("timeout"));
        await idle.Task.WaitAsync(timeout);
        Check(queue.Jobs.Single().Problem == "timeout" && finished.Single().Key == third.PackageKey, "continue after failure");
        idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Retry(first.PackageKey, "Nerinyan");
        await idle.Task.WaitAsync(timeout);
        Check(!queue.Jobs.Any() && finished.Count == 2 && finished[1].Item == first && finished[1].Mirror == "Nerinyan",
            "retry the original difficulty with a new mirror");

        idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BlockNext();
        queue.Enqueue(first, "");
        await store.Started.Task.WaitAsync(timeout);
        queue.Enqueue(second, "");
        queue.Remove(first.PackageKey);
        await idle.Task.WaitAsync(timeout);
        Check(finished.Count == 3 && finished.Last().Key == second.PackageKey, "cancellation advances");
        idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BlockNext();
        for (int i = 0; i < DownloadQueue.Capacity; i++)
            Check(queue.Enqueue(osu with { SetId = 1000 + i }, ""), "fill queue");
        Check(!queue.Enqueue(first, ""), "capacity");
        queue.Clear();
        await idle.Task.WaitAsync(timeout);
        Check(finished.Count == 3 && !queue.Jobs.Any(), "cancel all");
        Console.WriteLine("Download queue: order, identity, capacity, retry, removal and cancellation passed.");
    }

    private sealed class ControlledStore : IChartStore
    {
        public TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void BlockNext()
        {
            Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        public bool Contains(ChartOffer item) => false;
        public async Task<SavedChart> InstallAsync(ChartOffer item, Func<Stream, Task> write,
            Action checking, CancellationToken token)
        {
            if (Started.TrySetResult()) await Gate.Task.WaitAsync(token);
            return new(item.PackageKey, item.Title, false);
        }
    }
}
