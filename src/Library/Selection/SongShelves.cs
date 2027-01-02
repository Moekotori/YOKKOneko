using System.Collections.Immutable;
using YokkoNeko.Library.Dans;

namespace YokkoNeko.Library.Selection;

// Shelf entries remain keyed by the original song. Only favourited or recently
// played songs need portable links, so changing sources doesn't copy the catalog.
internal sealed record SongShelves(HashSet<string> Favourites, Dictionary<string, long> Recent)
{
    public ImmutableDictionary<string, ImmutableHashSet<string>> Collections { get; init; } =
        ImmutableDictionary<string, ImmutableHashSet<string>>.Empty;

    public ImmutableDictionary<string, string> RaceReplays { get; init; } = ImmutableDictionary<string, string>.Empty;
    public ImmutableDictionary<string, ImmutableHashSet<string>> RemovedRecordings { get; init; } =
        ImmutableDictionary<string, ImmutableHashSet<string>>.Empty;
    public ImmutableDictionary<string, bool> SvOverrides { get; init; } = ImmutableDictionary<string, bool>.Empty;
    public ImmutableDictionary<string, ImmutableList<SavedPracticeRange>> Practice { get; init; } =
        ImmutableDictionary<string, ImmutableList<SavedPracticeRange>>.Empty;
    public ImmutableList<TrainingGoal> Goals { get; init; } = [];
    public ImmutableDictionary<string, DanSongBest> DanPractice { get; init; } =
        ImmutableDictionary<string, DanSongBest>.Empty;

    public ImmutableDictionary<string, string> Osu { get; init; } =
        ImmutableDictionary.Create<string, string>(StringComparer.OrdinalIgnoreCase);

    public SongShelves WithoutRecording(string chart, string name, string? file)
    {
        var removed = RemovedRecordings.GetValueOrDefault(chart) ?? [];
        return this with
        {
            RemovedRecordings = RemovedRecordings.SetItem(chart, removed.Add(name)),
            RaceReplays = file != null && RaceReplays.GetValueOrDefault(chart) == file
                ? RaceReplays.Remove(chart) : RaceReplays
        };
    }

    public string Key(SongIndex index, int groupId)
    {
        var group = index.Groups[groupId];
        if (!Osu.IsEmpty)
            foreach (int id in group.Charts)
                if (index.Charts[id].OsuMd5 is { Length: 32 } hash && Osu.TryGetValue(hash, out var key))
                    return key;
        return group.Key;
    }

    public SongShelves Toggle(string key)
    {
        var favourites = new HashSet<string>(Favourites);
        if (!favourites.Add(key)) favourites.Remove(key);
        return (this with { Favourites = favourites }).Prune(key);
    }

    public SongShelves Played(string key)
    {
        var recent = new Dictionary<string, long>(Recent) { [key] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        var next = this with { Recent = recent };
        if (recent.Count <= 500) return next;
        string oldest = recent.MinBy(pair => pair.Value).Key;
        recent.Remove(oldest);
        return next.Prune(oldest);
    }

    // Use the complete song even if the user clicked a filtered 4K/7K row.
    public SongShelves Link(SongIndex index, int groupId, string key)
    {
        if (!Favourites.Contains(key) && !Recent.ContainsKey(key)) return this;
        var links = Osu;
        foreach (int id in index.Groups[groupId].Charts)
            if (index.Charts[id].OsuMd5 is { Length: 32 } hash)
                links = links.SetItem(hash, key);
        return links == Osu ? this : this with { Osu = links };
    }

    private SongShelves Prune(string key) => Osu.IsEmpty || Favourites.Contains(key) || Recent.ContainsKey(key)
        ? this : this with { Osu = Osu.RemoveRange(Osu.Where(pair => pair.Value == key).Select(pair => pair.Key)) };
}
