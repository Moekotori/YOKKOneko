using System.Runtime.CompilerServices;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Mixed;

public sealed class MixedEstimator : IDanEstimator
{
    private sealed record Cached(ManiaModSet Mods, DanEstimate Value);
    private readonly ConditionalWeakTable<PlayChart, Cached> results = new();
    private readonly SemaphoreSlim worker = new(1, 1);
    private MixedEngine? engine;
    private volatile bool disposed;
    private volatile bool releaseRequested;

    public DanEstimate Estimate(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        worker.Wait(token);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (results.TryGetValue(chart, out var cached) && cached.Mods.Equals(mods)) return cached.Value;
            var input = MixedChart.Prepare(chart, mods, token);
            if (input == null) return default;
            token.ThrowIfCancellationRequested();
            engine ??= new MixedEngine();
            var result = engine.Run(input, token);
            results.AddOrUpdate(chart, new(mods, result));
            return result;
        }
        catch
        {
            // A terminated JS call may leave the calculator's WASM stack dirty.
            Reset();
            token.ThrowIfCancellationRequested();
            throw;
        }
        finally
        {
            worker.Release();
            if (releaseRequested) ReleaseResources();
        }
    }

    private void Reset()
    {
        engine?.Dispose();
        engine = null;
    }

    public void ReleaseResources()
    {
        releaseRequested = true;
        if (!worker.Wait(0)) return;
        try
        {
            releaseRequested = false;
            Reset();
        }
        finally { worker.Release(); }
    }

    public void Dispose()
    {
        disposed = true;
        ReleaseResources();
    }
}
