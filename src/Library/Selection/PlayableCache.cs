using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// IDs only have meaning inside this immutable index, Mod set (including the
// seed), and scratch configuration. Evict the whole cache on projection change.
internal sealed class PlayableCache(SongIndex index, ManiaModSet mods, bool autoScratch)
{
    private const int MaxEntries = 6, MaxNotes = 80_000;
    private readonly LinkedList<(int Id, PlayChart Chart)> recent = [];
    private int notes;
    private readonly SemaphoreSlim[] slots = Enumerable.Range(0, 8).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    // Called on the background loader. Serialize misses for the same selection
    // so the preview and the star worker don't parse/transform it twice.
    public PlayChart Get(int id, CancellationToken token, PlayChart? loaded = null)
    {
        var slot = slots[id % slots.Length];
        slot.Wait(token);
        try
        {
            var cached = Find(id);
            if (cached != null) return loaded == null ? cached : cached.WithMediaFrom(loaded);
            var raw = loaded ?? PlayFiles.ReadNotes(index.Charts[id], token, autoScratch);
            var arranged = ManiaBeatmapModTransformer.Apply(raw, mods);
            token.ThrowIfCancellationRequested();
            // Never retain a round's full storyboard or other play-only media.
            if (loaded == null && arranged.Count <= MaxNotes) Store(id, arranged);
            return arranged;
        }
        finally { slot.Release(); }
    }

    private PlayChart? Find(int id)
    {
        lock (recent)
        {
            for (var item = recent.First; item != null; item = item.Next)
            {
                if (item.Value.Id != id) continue;
                recent.Remove(item);
                recent.AddFirst(item);
                return item.Value.Chart;
            }
        }
        return null;
    }

    private void Store(int id, PlayChart arranged)
    {
        lock (recent)
        {
            while (recent.Count >= MaxEntries || notes + arranged.Count > MaxNotes)
            {
                notes -= recent.Last!.Value.Chart.Count;
                recent.RemoveLast();
            }
            recent.AddFirst((id, arranged));
            notes += arranged.Count;
        }
    }
}
