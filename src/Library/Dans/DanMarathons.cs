using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Dans;

// One worker per directory. Only candidates are parsed, never their audio,
// backgrounds or samples. Retain spans, not playable charts or the lookup index.
internal sealed class DanMarathons(IndexedChart[] charts)
{
    private Dictionary<int, int[]>? byCount;

    public DanSong[] Read(PlayChart chart, ChartMetadata metadata, DanDefinition definition, CancellationToken token)
    {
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
            if (name.Length == 0)
            {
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
