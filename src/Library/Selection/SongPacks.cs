namespace YokkoNeko.Library.Selection;

public enum PackKind { All, Folder, Archive, Collection, LazerSet }

// A collection can contain one difficulty out of a set. Keep the original song and
// chart IDs so opening a pack needs neither another scan nor another copy of its files.
public sealed record SongPack(int Id, string Name, PackKind Kind, SongGroup[] Songs, int Four, int Seven, int Double = 0,
    int Nine = 0)
{
    internal static SongPack Create(int id, string name, PackKind kind, SongGroup[] songs, SongIndex index)
    {
        int four = 0, seven = 0, dual = 0, nine = 0;
        foreach (var song in songs)
            foreach (int chart in song.Charts)
                if (index.Charts[chart].Metadata.PlayKeys == 4) four++;
                else if (index.Charts[chart].Metadata.PlayKeys == 7) seven++;
                else if (index.Charts[chart].Metadata.PlayKeys == 9) nine++;
                else dual++;
        return new(id, name, kind, songs, four, seven, dual, nine);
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
            string relative = Path.GetRelativePath(root, file);
            int slash = relative.IndexOf(Path.DirectorySeparatorChar);
            if (slash > 0) Append(folders, relative[..slash], group);
            else if (first.File.Entry == null) Append(folders, "", group);
        }
        foreach (var (name, songs) in folders.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var first = index.Charts[songs[0].Charts[0]].File;
            if (first.Entry != null && songs.All(g => index.Charts[g.Charts[0]].File.Path == first.Path)) continue;
            string title = name.Length > 0 ? name : rootName.Length > 0 ? rootName : Path.GetFileName(scan.ResolvedPath!);
            Add(title.Length == 0 ? scan.ResolvedPath! : title, PackKind.Folder, songs.ToArray());
        }
        foreach (var (path, songs) in archives.OrderBy(p => Path.GetFileName(p.Key), StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            Add(Path.GetFileNameWithoutExtension(path), PackKind.Archive, songs.ToArray());
        }
        return packs.ToArray();

        void Add(string name, PackKind kind, SongGroup[] songs) =>
            packs.Add(SongPack.Create(packs.Count, name, kind, songs, index));

        static void Append(Dictionary<string, List<SongGroup>> groups, string key, SongGroup group)
        {
            if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = []);
            list.Add(group);
        }
    }
}
