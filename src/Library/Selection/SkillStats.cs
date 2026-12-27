using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Same units as the overall chart in PlayerStats. A limited sample shows its
// history, but can't win a "strength" or "focus" badge on a single chart.
public sealed record SkillStats(string Name, int Plays, int Charts, double Accuracy, double Rating,
    double[] Trend, string LatestTitle)
{
    public const double LongNoteRatio = .5;
    public int Highlight { get; private set; }

    public static SkillStats[] Read(IEnumerable<LocalScore> scores, int keys, StarAlgorithm algorithm)
    {
        var groups = new Dictionary<string, List<LocalScore>>();
        foreach (var score in scores)
        {
            if (score.Keys != keys || score.StarSystem != algorithm || score.Difficulty <= 0 ||
                score.Pattern is not { } skill || !Enum.IsDefined(skill) || skill == PatternSkill.None) continue;
            Add(NameFor(skill, keys), score);
            if (score.HoldRatio is >= LongNoteRatio and <= 1) Add("LN", score);
        }
        var rows = groups.Select(pair =>
        {
            var samples = pair.Value.OrderBy(s => s.Played).TakeLast(29).ToArray();
            var recent = samples.TakeLast(10).ToArray();
            var trend = PlayerStats.Trend(samples, keys, algorithm).TakeLast(20).ToArray();
            return new SkillStats(pair.Key, recent.Length, recent.Select(s => s.Chart).Distinct().Count(),
                recent.Average(s => s.Accuracy), trend[^1], trend, recent[^1].Title ?? "");
        }).OrderByDescending(x => x.Rating).ThenBy(x => x.Name, StringComparer.Ordinal).ToArray();

        var established = rows.Where(s => s.Plays >= 3 && s.Charts >= 2).ToArray();
        if (established.Length >= 2 && established[0].Rating - established[^1].Rating >= .01)
        {
            // Equal displayed ratings must not be separated by alphabetical order.
            foreach (var row in established)
            {
                double rating = Math.Round(row.Rating, 2);
                if (rating == Math.Round(established[0].Rating, 2)) row.Highlight = 1;
                else if (rating == Math.Round(established[^1].Rating, 2)) row.Highlight = -1;
            }
        }
        return rows;

        void Add(string name, LocalScore score)
        {
            if (!groups.TryGetValue(name, out var group)) groups.Add(name, group = []);
            group.Add(score);
        }
    }

    public static string NameFor(PatternSkill skill, int keys) => skill switch
    {
        PatternSkill.None => "",
        PatternSkill.Jumpstream when keys == 7 => "Chordstream",
        PatternSkill.Handstream when keys == 7 => "Bracketing",
        PatternSkill.Jack => "JackSpeed",
        _ => skill.ToString()
    };
}
