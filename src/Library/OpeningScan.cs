using System.Diagnostics;

namespace YokkoNeko.Library;

// Cold, interactive opens can publish one bounded batch while a slow disk is
// still being walked. Never expose the scanner's mutable lists or a database guess.
internal sealed class OpeningScan(IProgress<ScanProgress>? progress, CancellationToken stop) : IProgress<ScanProgress>
{
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly TaskCompletionSource<ScanResult> first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<IndexedChart> playable = new(256);
    private int inspected;

    public string? Root { get; set; }
    public Task<ScanResult> Ready => first.Task;
    public void Report(ScanProgress value) => progress?.Report(value);

    public void Offer(List<IndexedChart> charts, bool stable)
    {
        if (first.Task.IsCompleted || Stopwatch.GetElapsedTime(started).TotalMilliseconds < 150) return;
        for (; inspected < charts.Count && playable.Count < 256; inspected++)
        {
            stop.ThrowIfCancellationRequested();
            if (PlayFiles.Supported(charts[inspected])) playable.Add(charts[inspected]);
        }
        if (playable.Count < 16) return;
        var sets = BeatmapSet.Group(playable, [], stable, stop);
        first.SetResult(new(playable.AsReadOnly(), [], default, false)
        {
            Sets = sets, ResolvedPath = Root, LazerDatabase = playable[0].LazerDatabase, IsOpening = true
        });
    }
}
