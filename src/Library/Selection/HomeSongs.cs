using YokkoNeko.Library.Index;

namespace YokkoNeko.Library.Selection;

// The menu needs a small shuffle queue, not a live mount, search index or score history.
public sealed class HomeSongs
{
    private const int Limit = 32;
    private readonly IndexedChart[] queue;
    private int position;

    private HomeSongs(List<IndexedChart> tracks, IndexedChart? current)
    {
        queue = tracks.ToArray();
        Random.Shared.Shuffle(queue);
        position = -1;
        if (current == null || PlayFiles.IsVirtual(current)) return;
        var source = TrackFiles.PreviewSource(current);
        position = Array.FindIndex(queue, chart => TrackFiles.PreviewSource(chart) == source);
        if (position < 0)
        {
            queue = [current, .. queue];
            position = 0;
        }
    }

    public IndexedChart? Move(int step)
    {
        if (queue.Length == 0 || (queue.Length == 1 && position >= 0)) return null;
        position = position < 0 ? 0 : (position + Math.Sign(step) + queue.Length) % queue.Length;
        return queue[position];
    }

    public static HomeSongs Read(string directory, IndexedChart? current, CancellationToken token,
        CachedSelection? selection = null)
    {
        var sources = LibrarySources.Read(directory);
        if (sources.Active == LibrarySources.BuiltIn) return new([], null);
        string[] roots = sources.Active == LibrarySources.All ? sources.Roots : [sources.Active];
        var songs = new List<IndexedChart>(Limit);
        int seen = 0;
        foreach (string root in roots)
        {
            if (SongIndexCache.Read(directory, root, token) is not { } scan) continue;
            selection?.Add(root, scan);
            foreach (var set in scan.Sets)
            {
                token.ThrowIfCancellationRequested();
                if (set.Difficulties.FirstOrDefault(Playable) is not { } chart) continue;
                // Reservoir sampling gives every set one chance regardless of difficulty count.
                int slot = seen < Limit ? seen : Random.Shared.Next(seen + 1);
                seen++;
                if (slot >= Limit) continue;
                if (slot == songs.Count) songs.Add(chart);
                else songs[slot] = chart;
            }
        }
        return new(songs, current);
    }

    // Don't synthesize a full keysound mix just to start the menu.
    private static bool Playable(IndexedChart chart) =>
        PlayFiles.Supported(chart) && TrackFiles.PreviewSource(chart) != chart.File;
}
