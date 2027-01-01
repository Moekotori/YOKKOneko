namespace YokkoNeko.Library.Selection;

// Temporary join tables for a single rebuild. Keep client pack membership separate
// from the chosen playback file, so the same difficulty can belong to both clients.
internal sealed class CombinedSongs
{
    private sealed class Group(int order, int source, BeatmapSet original)
    {
        public readonly int Order = order, Source = source;
        public readonly BeatmapSet Original = original;
        public Group? Parent;
        private int count;
        private List<IndexedChart>? unique;

        // The ordinary case (an intact, already sorted set) needs no second list.
        public int Add(IndexedChart chart)
        {
            if (unique != null || count >= Original.Difficulties.Count ||
                !ReferenceEquals(Original.Difficulties[count], chart))
                (unique ??= CopyPrefix()).Add(chart);
            return count++;
        }

        public void Merge(int slot, IndexedChart copy, bool offline)
        {
            var current = (unique ?? Original.Difficulties)[slot];
            var next = OsuCopies.Merge(current, copy, offline);
            if (!ReferenceEquals(current, next)) (unique ??= CopyPrefix())[slot] = next;
        }

        private List<IndexedChart> CopyPrefix()
        {
            var result = new List<IndexedChart>(Math.Max(count, Original.Difficulties.Count));
            for (int i = 0; i < count; i++) result.Add(Original.Difficulties[i]);
            return result;
        }

        public void AppendToRoot()
        {
            if (Parent == null || count == 0) return;
            var target = Root();
            var rows = unique ?? Original.Difficulties;
            for (int i = 0; i < count; i++) target.Add(rows[i]);
        }

        public BeatmapSet? Finish()
        {
            if (Parent != null || count == 0) return null;
            if (unique == null && count == Original.Difficulties.Count) return Original;
            var rows = unique ?? CopyPrefix();
            rows.Sort(BeatmapSet.CompareDifficulty);
            return new(Original.Key, rows);
        }

        public Group Root()
        {
            var current = this;
            while (current.Parent != null) current = current.Parent;
            if (current != this) Parent = current;
            return current;
        }
        public void Join(Group other)
        {
            var a = Root();
            var b = other.Root();
            if (a.Order < b.Order) b.Parent = a;
            else if (b.Order < a.Order) a.Parent = b;
        }
    }

    // This key stays fixed when a better physical copy takes over or the set is sorted.
    private readonly record struct Match(Group Group, int Slot, int Ordinal);
    private readonly IReadOnlyList<ScanResult> scans;
    private readonly Dictionary<SongLocation, Match> files = [];
    private readonly Dictionary<string, (Match Row, string? Sha)> hashes = new(StringComparer.OrdinalIgnoreCase);
    private int[] ids = [];
    private readonly List<Group> groups = [];

    public static CombinedSongs? IfDuplicates(ScanResult scan, CancellationToken token)
    {
        // Keep the light single-source path for libraries without duplicate osu! maps.
        HashSet<string>? seen = null;
        foreach (var chart in scan.Charts)
        {
            token.ThrowIfCancellationRequested();
            if (chart.OsuMd5 is not { Length: 32 } hash || !PlayFiles.Supported(chart)) continue;
            if (!(seen ??= new(StringComparer.OrdinalIgnoreCase)).Add(hash)) return new([scan], token);
        }
        return null;
    }

    public CombinedSongs(IReadOnlyList<ScanResult> scans, CancellationToken token)
    {
        this.scans = scans;
        // Reserve for playable layouts only, bounded to one home preload.
        int budget = CachedSelection.ChartLimit, locations = 0, checksums = 0;
        foreach (var scan in scans)
        {
            int take = Math.Min(scan.Charts.Count, budget);
            for (int i = 0; i < take; i++)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                var chart = scan.Charts[i];
                if (!PlayFiles.SupportsLayout(chart)) continue;
                locations++;
                if (chart.OsuMd5 is { Length: 32 }) checksums++;
            }
            budget -= take;
            if (budget == 0) break;
        }
        files.EnsureCapacity(locations);
        hashes.EnsureCapacity(checksums);
        var online = scans.Any(scan => scan.LazerDatabase != null)
            ? new Dictionary<(int Id, string Artist, string Title), Group>() : null;
        int ordinal = 0;
        // Prefer connected sources, then loose files with direct access to samples,
        // then the containing folder over individually mounted difficulties.
        foreach (int i in Enumerable.Range(0, scans.Count).OrderBy(i => scans[i].IsOffline)
                     .ThenBy(i => scans[i].LazerDatabase != null).ThenByDescending(i => scans[i].Charts.Count))
        {
            foreach (var set in scans[i].Sets)
            {
                token.ThrowIfCancellationRequested();
                Group? group = null;
                foreach (var chart in set.Difficulties)
                {
                    if (!PlayFiles.Supported(chart)) continue;
                    if (group == null)
                    {
                        groups.Add(group = new(groups.Count, i, set));
                        // A stable folder and a lazer set may have no difficulty in common.
                        // This joins the song only. Never discard a revision based on online IDs.
                        var m = chart.Metadata;
                        if (online != null && m.Osu != null && chart.Source is ChartSource.Local or ChartSource.Lazer &&
                            (m.BeatmapSetId ?? m.Osu.Stable?.BeatmapSetId) is > 0 and var id)
                        {
                            var key = (id, m.Artist, m.Title);
                            if (!online.TryGetValue(key, out var earlier)) online.Add(key, group);
                            else if ((scans[earlier.Source].LazerDatabase != null) != (scans[i].LazerDatabase != null))
                                group.Join(earlier);
                        }
                    }
                    var location = new SongLocation(chart);
                    if (files.TryGetValue(location, out var same))
                    {
                        group.Join(same.Group);
                        continue;
                    }
                    if (chart.OsuMd5 is { Length: 32 } hash && hashes.TryGetValue(hash, out var match) &&
                        (chart.Sha256 == null || match.Sha == null ||
                         string.Equals(chart.Sha256, match.Sha, StringComparison.OrdinalIgnoreCase)))
                    {
                        same = match.Row;
                        if (match.Sha == null && chart.Sha256 != null) hashes[hash] = (same, chart.Sha256);
                        group.Join(same.Group);
                        same.Group.Merge(same.Slot, chart, scans[i].IsOffline && !scans[same.Group.Source].IsOffline);
                        files.Add(location, same);
                        continue;
                    }
                    var row = new Match(group, group.Add(chart), ordinal++);
                    files.Add(location, row);
                    if (chart.OsuMd5 is { Length: 32 } md5) hashes.TryAdd(md5, (row, chart.Sha256));
                }
            }
        }
    }

    public IEnumerable<BeatmapSet> Sets(CancellationToken token)
    {
        var result = new List<BeatmapSet>(groups.Count);
        foreach (var group in groups)
        {
            token.ThrowIfCancellationRequested();
            group.AppendToRoot();
        }
        foreach (var group in groups)
        {
            token.ThrowIfCancellationRequested();
            if (group.Finish() is { } set) result.Add(set);
        }
        return result.OrderBy(s => s.Metadata.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => files[new(s.Difficulties[0])].Group.Root().Source);
    }

    public SongPack[] Packs(SongIndex index, CancellationToken token, string rootName = "")
    {
        // Physical copies share an ordinal. Only their final ID changes when groups are sorted.
        ids = new int[index.Charts.Length];
        for (int i = 0; i < index.Charts.Length; i++) ids[files[new(index.Charts[i])].Ordinal] = i;
        var packs = new List<SongPack>();
        for (int i = 0; i < scans.Count; i++)
            foreach (var pack in SongPacks.Build(scans[i], index, token, rootName, this, i))
                packs.Add(pack with { Id = packs.Count });
        return packs.ToArray();
    }

    public int Find(IndexedChart chart) => files.TryGetValue(new(chart), out var row)
        ? ids[row.Ordinal] : chart.OsuMd5 is { } md5 ? Find(md5) : -1;
    public int Find(string md5) => hashes.TryGetValue(md5, out var match) ? ids[match.Row.Ordinal] : -1;

    public IEnumerable<(SongGroup Group, IndexedChart First)> Members(int source, SongIndex index, CancellationToken token)
    {
        foreach (var set in scans[source].Sets)
        {
            token.ThrowIfCancellationRequested();
            IndexedChart? first = null;
            SongGroup? song = null;
            List<int>? subset = null;
            int count = 0;
            foreach (var chart in set.Difficulties)
            {
                if (!files.TryGetValue(new(chart), out var row)) continue;
                int id = ids[row.Ordinal];
                first ??= chart;
                song ??= index.GroupOf(id);
                if (subset == null && (count == song.Charts.Length || song.Charts[count] != id))
                    subset = [..song.Charts.AsSpan(0, count)];
                subset?.Add(id);
                count++;
            }
            if (song == null) continue;
            if (subset != null) song = song with { Charts = subset.Distinct().ToArray() };
            else if (count < song.Charts.Length) song = song with { Charts = song.Charts[..count] };
            yield return (song, first!);
        }
    }
}
