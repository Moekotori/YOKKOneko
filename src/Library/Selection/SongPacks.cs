namespace YokkoNeko.Library.Selection;

public enum PackKind { All, Folder, Archive, Collection, LazerSet, Artist, Creator, Added, Stars, Status, Bpm, Source, LastPlayed, Title,
    Length, Ranked, Grade, Keys, Favourites }

// A collection can contain one difficulty out of a set. Keep the original song and
// chart IDs so opening a pack needs neither another scan nor another copy of its files.
public sealed record SongPack(int Id, string Name, PackKind Kind, SongGroup[] Songs, int Four, int Seven, int Double = 0,
    int Nine = 0, int Five = 0, int Six = 0, int Eight = 0, int Ten = 0)
{
    public int ChartCount => Four + Five + Six + Seven + Eight + Nine + Ten + Double;

    internal static SongPack Create(int id, string name, PackKind kind, SongGroup[] songs, SongIndex index)
    {
        var counts = new KeyCounts();
        foreach (var song in songs)
            foreach (int chart in song.Charts)
                counts.Add(index.Charts[chart].Metadata);
        return new(id, name, kind, songs, counts.Four, counts.Seven, counts.Double, counts.Nine,
            counts.Five, counts.Six, counts.Eight, counts.Ten);
    }
}

internal static class SongPacks
{
    public static SongPack[] Build(ScanResult scan, SongIndex index, CancellationToken token, string rootName,
        CombinedSongs? combined = null, int source = 0)
    {
        var packs = new List<SongPack>();
        var folders = new Dictionary<string, List<SongGroup>>(StringComparer.Ordinal);
        var archives = new Dictionary<string, List<SongGroup>>(StringComparer.Ordinal);
        if (scan.Collections.Count != 0)
        {
            Dictionary<IndexedChart, int>? ids = null;
            if (combined == null)
            {
                ids = new(index.Charts.Length, ReferenceEqualityComparer.Instance);
                for (int i = 0; i < index.Charts.Length; i++) ids.Add(index.Charts[i], i);
            }
            foreach (var collection in scan.Collections)
            {
                token.ThrowIfCancellationRequested();
                var bySong = new Dictionary<int, List<int>>();
                var seen = new HashSet<int>();
                void Include(int id)
                {
                    if (id < 0 || !seen.Add(id)) return;
                    var song = index.GroupOf(id);
                    if (!bySong.TryGetValue(song.Id, out var row)) bySong.Add(song.Id, row = []);
                    row.Add(id);
                }
                int missing = 0, matched = 0;
                int count = collection.Charts.Count + (combined == null ? 0 : collection.MissingMd5.Count);
                for (int position = 0; position < count; position++)
                {
                    token.ThrowIfCancellationRequested();
                    if (combined != null && missing < collection.MissingMd5.Count && collection.Position(missing) == position)
                    {
                        Include(combined.Find(collection.MissingMd5[missing++]));
                        continue;
                    }
                    var chart = collection.Charts[matched++];
                    Include(combined?.Find(chart) ?? ids!.GetValueOrDefault(chart, -1));
                }
                if (bySong.Count > 0)
                    Add(collection.Name, PackKind.Collection,
                        bySong.Select(p => index.Groups[p.Key] with { Charts = p.Value.ToArray() }).ToArray());
            }
        }

        var members = combined?.Members(source, index, token) ??
            index.Groups.Select(group => (group, index.Charts[group.Charts[0]]));
        string? prefix = scan.ResolvedPath;
        if (prefix != null && !Path.EndsInDirectorySeparator(prefix)) prefix += Path.DirectorySeparatorChar;
        foreach (var (group, first) in members)
        {
            token.ThrowIfCancellationRequested();
            if (first.Source == ChartSource.Lazer)
            {
                var m = first.Metadata;
                Add(string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode, PackKind.LazerSet, [group]);
                continue;
            }
            string file = first.File.Path;
            if (first.File.Entry != null)
                Append(archives, file, group);

            // A pack directory can hold subdirectories per track or many individual archives.
            // Directly opened files and archives at the library root need no duplicate folder.
            if (scan.ResolvedPath is not { } root || file == root) continue;
            // Scanner paths are already absolute. Avoid normalizing both paths
            // and allocating the whole relative file name for every set.
            var relative = file.StartsWith(prefix!, StringComparison.Ordinal)
                ? file.AsSpan(prefix!.Length) : Path.GetRelativePath(root, file).AsSpan();
            int slash = relative.IndexOf(Path.DirectorySeparatorChar);
            if (slash > 0) Append(folders, relative[..slash].ToString(), group);
            else if (first.File.Entry == null) Append(folders, "", group);
        }
        foreach (var (name, songs) in folders.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var first = index.Charts[songs[0].Charts[0]].File;
            if (first.Entry != null && songs.All(g => index.Charts[g.Charts[0]].File.Path == first.Path)) continue;
            string title = name.Length > 0 ? name : rootName.Length > 0 ? rootName : Path.GetFileName(scan.ResolvedPath!);
            Add(title.Length == 0 ? scan.ResolvedPath! : title, PackKind.Folder, Members(songs));
        }
        foreach (var (path, songs) in archives.OrderBy(p => Path.GetFileName(p.Key), StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            Add(Path.GetFileNameWithoutExtension(path), PackKind.Archive, Members(songs));
        }
        return packs.ToArray();

        void Add(string name, PackKind kind, SongGroup[] songs) =>
            packs.Add(SongPack.Create(packs.Count, name, kind, songs, index));

        // An unpacked set and its OSZ can both belong to this folder. Their
        // shared difficulty has a single ID, even when one copy adds more keys.
        SongGroup[] Members(List<SongGroup> songs)
        {
            if (combined == null || songs.Count < 2) return songs.ToArray();
            return songs.GroupBy(g => g.Id).Select(group =>
            {
                var first = group.First();
                return group.Count() == 1 ? first :
                    first with { Charts = group.SelectMany(g => g.Charts).Distinct().ToArray() };
            }).ToArray();
        }

        static void Append(Dictionary<string, List<SongGroup>> groups, string key, SongGroup group)
        {
            if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = []);
            list.Add(group);
        }
    }
}
