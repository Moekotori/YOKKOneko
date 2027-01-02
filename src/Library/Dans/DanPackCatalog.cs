using YokkoNeko.Core.Dans;

namespace YokkoNeko.Library.Dans;

// Availability belongs to the same snapshot as the playable courses. A lone
// difficulty, duplicate export or placeholder must not suppress a whole set.
public sealed class DanPackCatalog
{
    private readonly (int Keys, string Name)[] series;
    private readonly Dictionary<int, HashSet<int>> installed = [];
    private readonly Dictionary<int, (DanPack Pack, DanMap Map)> tracks = [];

    internal DanPackCatalog(DanDirectory directory)
    {
        series = DanPacks.All.Select(p => (p.Keys, Name: p.Series))
            .Concat(directory.Entries.Where(e => !e.Rules.Sequential).Select(e => (e.Keys, Name: e.Definition.Series)))
            .Distinct().OrderBy(item => item.Keys).ToArray();
        foreach (var entry in directory.Entries)
        foreach (var track in entry.Tracks)
        {
            var chart = directory.Charts[track.Index].Metadata;
            if (DanPacks.Match(chart) is not { } pack) continue;
            if (!installed.TryGetValue(pack.SetId, out var ids))
            {
                installed.Add(pack.SetId, ids = []);
            }
            var map = pack.Map(chart);
            if (map.Id == 0 && !(chart.BeatmapId > 0) && pack.Maps.Count == 1) map = pack.Maps[0];
            tracks[track.Index] = (pack, map);
            if (map.Id > 0) ids.Add(map.Id);
        }
    }

    public string[] Series(int keys) => series.Where(s => keys == 0 || s.Keys == keys)
        .Select(s => s.Name).Distinct().ToArray();

    public int Installed(DanPack pack) => installed.TryGetValue(pack.SetId, out var ids)
        ? ids.Count : 0;

    public bool Installed(DanPack pack, DanMap map) =>
        installed.TryGetValue(pack.SetId, out var ids) && ids.Contains(map.Id);

    public bool Contains(int setId, int index) => tracks.TryGetValue(index, out var item) && item.Pack.SetId == setId;
    public bool HasCourses(int setId) => installed.ContainsKey(setId);

    internal bool Matches(int index, string[] words) => tracks.TryGetValue(index, out var item) &&
        Matches(item.Pack, item.Map, words);

    public DanPack[] Missing(string query, int keys, string series)
    {
        string[] words = query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return DanPacks.All.Where(p => (keys == 0 || keys == p.Keys) && Matches(p, series, words)).ToArray();
    }

    private bool Matches(DanPack pack, string series, string[] words)
    {
        installed.TryGetValue(pack.SetId, out var ids);
        foreach (var map in pack.Maps)
        {
            string name = map.Series ?? pack.Series;
            if (ids?.Contains(map.Id) == true || series.Length > 0 && name != series) continue;
            if (Matches(pack, map, words)) return true;
        }
        return false;
    }

    private static bool Matches(DanPack pack, DanMap map, string[] words) =>
        words.All(word => (map.Series ?? pack.Series).Contains(word, StringComparison.OrdinalIgnoreCase) ||
            pack.Title.Contains(word, StringComparison.OrdinalIgnoreCase) ||
            map.Version?.Contains(word, StringComparison.OrdinalIgnoreCase) == true ||
            int.TryParse(word, out int id) && id == pack.SetId);
}
