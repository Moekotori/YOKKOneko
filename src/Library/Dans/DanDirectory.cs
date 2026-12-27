using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

// Song indices are valid only for the immutable chart array used to build this directory.
public sealed record DanTrack(int Index, int Number, string Title, int DurationMs, int Notes, byte[] Density);
public sealed record DanEntry(DanDefinition Definition, string Edition, int Keys, DanTrack[] Tracks, DanSong[] Songs)
{
    public DanRules Rules => Definition.Rules;
    public string Name => Definition.Series == Definition.Rank ? Definition.Rank : $"{Definition.Series}  ·  {Definition.Rank}";
    public int TrackSlot(int song) => Rules.Independent ? song : 0;

    public (int StartMs, int EndMs) PreviewRange(int part, int? previewTimeMs)
    {
        var song = Songs[part];
        // A marathon's authored cue may belong to a different song.
        int start = Rules.Independent && previewTimeMs is > 0 && previewTimeMs < song.EndMs
            ? previewTimeMs.Value : Math.Max(0, song.StartMs);
        return (start, song.EndMs);
    }

    public bool Matches(string[] words) => words.All(word => Name.Contains(word, StringComparison.OrdinalIgnoreCase) ||
        Edition.Contains(word, StringComparison.OrdinalIgnoreCase) ||
        Songs.Any(t => t.Title.Contains(word, StringComparison.OrdinalIgnoreCase)));
}

public sealed class DanDirectory
{
    public IndexedChart[] Charts { get; }
    public DanEntry[] Entries { get; }
    public DanDirectory(IndexedChart[] charts, JudgeStyle preference, CancellationToken token = default, bool mobile = false)
    {
        Charts = charts;
        List<DanEntry> entries = [];
        Dictionary<(int Keys, string Group, string Source), List<DanTrack>> split = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        var marathons = new DanMarathons(charts);
        for (int i = 0; i < charts.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var chart = charts[i];
            if (!DanRecognition.Candidate(chart) || !seen.Add(SongHistory.Identity(chart))) continue;
            var m = chart.Metadata;
            var definition = DanRuleBook.Identify(m, preference, mobile);
            PlayChart notes;
            try { notes = PlayFiles.ReadNotes(chart, token); }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException) { continue; }
            if (notes.Keys != m.Keys || notes.Count < 2) continue;
            var part = DanRecognition.Part(chart, definition);
            var songs = part == null ? marathons.Read(notes, m, definition, token) : [];
            if (part == null && songs.Length < 2) continue;
            var track = new DanTrack(i, part?.Number ?? 1, part?.Name ?? "", notes.EndMs, notes.Count,
                ChartPreview.Build(notes, notes.EndMs + 1d, token, includeTimes: false).Density);
            if (part is { } stage)
            {
                string source = definition.Rules.Family == DanFamily.Celestial ? "" :
                    chart.LazerSetId?.ToString() ??
                    (chart.File.Entry == null ? Path.GetDirectoryName(chart.File.Path) ?? "" :
                        $"{chart.File.Path}|{chart.File.Container}|{Path.GetDirectoryName(chart.File.Entry)}");
                var key = (notes.Keys, stage.Group, source);
                if (!split.TryGetValue(key, out var group)) split[key] = group = [];
                group.Add(track);
                continue;
            }
            entries.Add(new(definition, m.Title, notes.Keys, [track], songs));
        }

        foreach (var (key, groupTracks) in split)
        {
            token.ThrowIfCancellationRequested();
            var tracks = groupTracks;
            var first = charts[tracks[0].Index].Metadata;
            var def = DanRuleBook.Identify(first, preference, mobile);
            bool celestial = def.Rules.Family == DanFamily.Celestial;
            if (celestial)
            {
                // Prefer the submitted version of each slot over local duplicates.
                tracks.RemoveAll(t => t.Number > def.Rules.Required);
                if (tracks.All(t => t.Number == 0))
                {
                    var unique = tracks.DistinctBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
                        .OrderBy(t => charts[t.Index].Metadata.BeatmapId).Take(def.Rules.Required);
                    tracks = unique.Select((t, i) => t with { Number = i + 1 }).ToList();
                }
            }
            var parts = tracks.Where(t => t.Number > 0).GroupBy(t => t.Number)
                .Select(g => g.MaxBy(t => charts[t.Index].Metadata.BeatmapId ?? 0)!)
                .OrderBy(t => t.Number).ToArray();
            if (parts.Length == 0) continue;
            if (!celestial)
            {
                if (parts.Length < 2 || parts[0].Number != 1) continue;
                // Do not turn alternate difficulties of the same recording into
                // stages. Virtual charts need distinct song titles instead.
                if (parts.Select(t => charts[t.Index].Audio).Distinct().Count() < 2 &&
                    (charts[parts[0].Index].Audio != null ||
                     parts.DistinctBy(t => t.Title, StringComparer.OrdinalIgnoreCase).Count() < 2)) continue;
                def = def with { Series = key.Group, Rank = key.Group,
                    Rules = def.Rules with { Required = parts[^1].Number }, ExpectedSongs = 1 };
            }
            var songs = parts.Select(t => new DanSong(0, t.DurationMs, t.Notes, 0, default, t.Title)).ToArray();
            entries.Add(new(def, first.Title, key.Keys, parts, songs));
        }
        Entries = entries.OrderBy(e => e.Keys)
            .ThenBy(e => e.Rules.Family == DanFamily.Local ? int.MaxValue : (int)e.Rules.Family)
            .ThenBy(e => e.Definition.Series, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Definition.Order).ThenBy(e => e.Definition.Rank, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Edition, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public int[] Search(string query, int keys = 0, string series = "")
    {
        string[] words = query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(0, Entries.Length).Where(i =>
            (keys == 0 || Entries[i].Keys == keys) &&
            (series == "" || Entries[i].Definition.Series == series) && Entries[i].Matches(words)).ToArray();
    }

}
