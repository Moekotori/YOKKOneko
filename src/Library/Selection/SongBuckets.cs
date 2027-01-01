namespace YokkoNeko.Library.Selection;

// Membership arrives in song order. Reuse a small list of difficulty IDs per
// label instead of creating a grouping and iterators for every song.
internal sealed class SongBuckets(SongIndex index)
{
    private sealed class Bucket
    {
        public readonly List<SongGroup> Songs = [];
        public readonly List<int> Pending = [];
    }

    private readonly Dictionary<string, Bucket> byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Bucket> touched = [];

    public void Add(string label, int id)
    {
        if (!byName.TryGetValue(label, out var bucket)) byName.Add(label, bucket = new());
        if (bucket.Pending.Count == 0) touched.Add(bucket);
        bucket.Pending.Add(id);
    }

    public void Finish(SongGroup song)
    {
        foreach (var bucket in touched)
        {
            var ids = bucket.Pending;
            bucket.Songs.Add(ids.Count == song.Charts.Length ? song : ids.Count == 1 ? index.Single(ids[0]) :
                song with { Charts = ids.ToArray() });
            ids.Clear();
        }
        touched.Clear();
    }

    public void AppendTo(List<SongPack> packs, PackKind kind, Func<string, int> order, CancellationToken token)
    {
        int next = index.Packs.Length;
        foreach (string name in byName.Keys.OrderBy(order).ThenBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            packs.Add(SongPack.Create(next++, name, kind, byName[name].Songs.ToArray(), index));
        }
    }
}
