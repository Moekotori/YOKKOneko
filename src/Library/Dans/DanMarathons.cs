using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Dans;

// One worker per directory. Only candidates are parsed, never their audio,
// backgrounds or samples. Retain spans, not playable charts or the lookup index.
public sealed class DanMarathons
{
    private readonly IndexedChart[] charts;
    private Dictionary<int, int[]>? byCount;

    internal DanMarathons(IndexedChart[] charts) => this.charts = charts;

    // A normal launch already has the verified chart. Use its metadata and
    // known setlists, without opening the directory or reading other charts.
    public static DanSong[] ForResults(IndexedChart chart, PlayChart notes, CancellationToken token)
    {
        if (notes.Keys != chart.Metadata.Keys || notes.Count < 2 || !DanRecognition.Candidate(chart)) return [];
        var definition = DanRuleBook.Identify(chart.Metadata, JudgeStyle.OsuStable);
        if (DanRecognition.Part(chart, definition) != null) return [];
        return new DanMarathons([]).Read(notes, chart.Metadata, definition, token, out _);
    }

    internal DanSong[] Read(PlayChart chart, ChartMetadata metadata, DanDefinition definition, CancellationToken token,
        out bool searchedLibrary)
    {
        searchedLibrary = false;
        var titles = DanSongTitles.Read(metadata, definition);
        int expected = definition.ExpectedSongs > 0 ? definition.ExpectedSongs : titles.Length;
        var songs = DanSegments.Find(chart, expected, token);
        if (songs.Length < 2) return [];
        var skills = DanSongTitles.Skills(definition);
        if (definition.Rules.Family == DanFamily.Malody)
        {
            var set = MalodySetlists.Resolve(definition, songs);
            if (titles.Length == 0) titles = set.Titles;
            skills = set.Skills;
        }
        for (int i = 0; i < songs.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            string name = titles.Length == songs.Length ? titles[i] : "";
            if (name.Length == 0 && charts.Length > 0)
            {
                searchedLibrary = true;
                byCount ??= Enumerable.Range(0, charts.Length).Where(n => charts[n].Metadata.NoteCount > 0)
                    .GroupBy(n => charts[n].Metadata.NoteCount!.Value).ToDictionary(g => g.Key, g => g.ToArray());
                if (byCount.TryGetValue(songs[i].Notes, out var candidates))
                    name = DanSongMatch.Find(chart, songs[i], charts, candidates, token);
            }
            songs[i] = songs[i] with { Title = name, Skill = skills.Length == songs.Length ? skills[i] : "" };
        }
        return songs;
    }
}
