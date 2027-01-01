namespace YokkoNeko.Library.Selection;

// A short return trip through a set should not reopen and hash every .osu.
// Keep only validated metadata, scoped to one mounted index.
public sealed class RecentChartDetails
{
    private const int Capacity = 16;
    private readonly Dictionary<int, IndexedChart> charts = new(Capacity);
    private readonly Queue<int> order = new(Capacity);
    private CancellationTokenSource? pending;
    private long lastRequest = -100;

    public IndexedChart? Get(int index) => charts.GetValueOrDefault(index);

    // Called on the selection thread. Show indexed fields immediately and
    // skip opening intermediate files when keys are repeating.
    public async Task<bool> SelectAsync(int index, IndexedChart chart)
    {
        pending?.Cancel();
        long now = Environment.TickCount64;
        bool repeating = now - lastRequest < 100;
        lastRequest = now;
        if (chart.Sha256 != null || charts.ContainsKey(index)) return false;
        using var request = pending = new CancellationTokenSource();
        try
        {
            if (repeating) await Task.Delay(55, request.Token);
            var result = await chart.ReadDetailsAsync(request.Token);
            if (request.IsCancellationRequested) return false;
            if (order.Count == Capacity) charts.Remove(order.Dequeue());
            order.Enqueue(index);
            charts.Add(index, result);
            return true;
        }
        catch (Exception) when (request.IsCancellationRequested) { return false; }
        finally { if (pending == request) pending = null; }
    }

    public void Clear()
    {
        pending?.Cancel();
        lastRequest = -100;
        charts.Clear();
        order.Clear();
    }
}
