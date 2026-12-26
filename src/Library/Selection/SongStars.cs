using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record SongRating(ChartDifficulty Difficulty, int EndMs);

// One projection per immutable song index, algorithm, layout and Mod set.
// A superseded job can never publish a result into the next projection.
public sealed class SongStars(SongIndex index, StarCache cache, StarAlgorithm algorithm,
    ManiaModSet mods, bool autoScratch)
{
    private readonly SongRating?[] rows = new SongRating?[index.Charts.Length];
    private static readonly SongRating unavailable = new(default, -1);
    public StarAlgorithm Algorithm => algorithm;
    public bool Matches(StarAlgorithm requested, ManiaModSet active, bool scratch) =>
        requested == algorithm && mods.Equals(active) && autoScratch == scratch;

    public SongRating? Get(int id) => Volatile.Read(ref rows[id]) is { EndMs: >= 0 } result ? result : null;
    public bool Pending(int id) => Volatile.Read(ref rows[id]) == null;

    // Selected difficulty first, then the other visible badges and card strips.
    // Yield between batches so the selection can change without waiting for all rows.
    public async Task ResolveVisibleAsync(int[] ids, Action refreshed, CancellationToken token)
    {
        if (!ids.Any(Pending)) return;
        await Task.Delay(85, token);
        for (int start = 0; start < ids.Length;)
        {
            int end = Math.Min(ids.Length, start == 0 ? 1 : start + 5);
            await Task.Run(() =>
            {
                for (int i = start; i < end; i++) Resolve(ids[i], token);
            }, token);
            token.ThrowIfCancellationRequested();
            refreshed();
            start = end;
        }
    }

    // The upstream calculator is synchronous. Serialize expensive calls across
    // rapid changes, and let a cancelled waiter leave without reading a file.
    public void Resolve(int id, CancellationToken token, PlayChart? notes = null)
    {
        token.ThrowIfCancellationRequested();
        if (!Pending(id)) return;
        cache.Worker.Wait(token);
        try
        {
            if (!Pending(id)) return;
            var chart = index.Charts[id];
            string? key = mods.IsEmpty
                ? $"{algorithm}-{chart.Metadata.Format}-{chart.Metadata.Bms(autoScratch).Automatic}-{SongHistory.Identity(chart)}"
                : null;
            if (key != null && cache.Find(key, token) is { } saved)
            {
                Volatile.Write(ref rows[id], saved);
                return;
            }
            var raw = notes ?? PlayFiles.ReadNotes(chart, token, autoScratch);
            var transformed = ManiaBeatmapModTransformer.Apply(raw, mods);
            var rating = new SongRating(ChartDifficulty.Calculate(transformed, mods, token, algorithm), transformed.EndMs);
            token.ThrowIfCancellationRequested();
            Volatile.Write(ref rows[id], rating);
            if (key != null) cache.Store(key, rating);
        }
        catch (Exception ex) when (ScanBuilder.FileError(ex) || ex is InvalidOperationException or FormatException or OverflowException)
        {
            // A deleted or corrupt file must not prevent browsing other difficulties.
            Volatile.Write(ref rows[id], unavailable);
        }
        finally { cache.Worker.Release(); }
    }
}
