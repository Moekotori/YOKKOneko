using YokkoNeko.Core;

namespace YokkoNeko.Library;

public sealed record BeatmapSet(string Key, IReadOnlyList<IndexedChart> Difficulties)
{
    public ChartMetadata Metadata => Difficulties[0].Metadata;
    public LibraryFile? Cover => Difficulties.FirstOrDefault(c => c.Background != null)?.Background;

    internal static IReadOnlyList<BeatmapSet> Group(List<IndexedChart> charts, List<BeatmapSet> kept,
        bool stable, CancellationToken token)
    {
        if (charts.Count == 0) return kept.AsReadOnly();
        var groups = new Dictionary<string, List<IndexedChart>>(StringComparer.Ordinal);
        foreach (var chart in charts)
        {
            token.ThrowIfCancellationRequested();
            var key = Identity(chart, stable);
            if (!groups.TryGetValue(key, out var bucket)) groups[key] = bucket = [];
            bucket.Add(chart);
        }
        var sets = new List<BeatmapSet>(groups.Count);
        foreach (var (key, difficulties) in groups)
        {
            difficulties.Sort(CompareDifficulty);
            sets.Add(new(key, difficulties.AsReadOnly()));
        }
        return ScanOrder.Merge(kept, sets, static (a, b) =>
        {
            int result = string.Compare(a.Metadata.Title, b.Metadata.Title, StringComparison.OrdinalIgnoreCase);
            return result != 0 ? result : string.CompareOrdinal(a.Key, b.Key);
        }, token).AsReadOnly();
    }

    private static string Identity(IndexedChart chart, bool stable)
    {
        // Scope online IDs to their actual container. Copies may have different audio or edits.
        if (chart.LazerSetId is { } id) return $"lazer:{id:N}";
        var m = chart.Metadata;
        string folder = chart.File.Entry != null
            ? chart.File.Path + "\0" + (chart.File.Container is { } nested ? nested + "\0" : "") +
                Path.GetDirectoryName(chart.File.Entry!.Replace('\\', '/'))
            : Path.GetDirectoryName(chart.File.Path)!;
        if (m.Format == ChartFormat.Bms) return "bms:" + folder;
        if (m.Format == ChartFormat.Djmax) return $"djmax:{folder}\0{m.Title}";
        if (m.Format == ChartFormat.Etterna) return $"simfile:{folder}\0{m.Artist}\0{m.Title}";
        if (stable && chart.Source == ChartSource.Local && m.Osu != null) return "stable:" + folder;
        string family = m.Osu != null ? "osu" : m.Format.ToString();
        if ((m.BeatmapSetId ?? m.Osu?.Stable?.BeatmapSetId) is > 0 and var online)
            return $"{family}:{folder}\0{online}";
        return $"local:{family}:{folder}\0{m.Artist}\0{m.Title}\0{m.AudioName}";
    }

    internal static int CompareDifficulty(IndexedChart a, IndexedChart b)
    {
        var x = a.Metadata;
        var y = b.Metadata;
        int result = x.Format.CompareTo(y.Format);
        if (result == 0) result = Nullable.Compare(x.Keys, y.Keys);
        if (result == 0) result = Nullable.Compare(x.Osu?.StarRating, y.Osu?.StarRating);
        if (result == 0) result = Nullable.Compare(x.Osu?.OverallDifficulty, y.Osu?.OverallDifficulty);
        if (result == 0 && x.Format is ChartFormat.Bms or ChartFormat.Etterna or ChartFormat.O2Jam)
        {
            int.TryParse(x.PlayLevel, out var left);
            int.TryParse(y.PlayLevel, out var right);
            result = left.CompareTo(right);
        }
        if (result == 0) result = Nullable.Compare(x.NoteCount, y.NoteCount);
        if (result == 0) result = string.CompareOrdinal(x.Difficulty, y.Difficulty);
        if (result == 0) result = string.CompareOrdinal(a.File.Path, b.File.Path);
        if (result == 0) result = string.CompareOrdinal(a.File.Entry, b.File.Entry);
        return result != 0 ? result : x.DifficultyIndex.CompareTo(y.DifficultyIndex);
    }
}
