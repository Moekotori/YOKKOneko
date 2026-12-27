using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record RatingCalculator(
    Func<PatternRows, double, CancellationToken, float[]?> Score,
    Func<float[], CancellationToken, float[]?> Aggregate);

public sealed record RatedSkill(string Name, float Rating, float Peak, string Title, double Accuracy);

public sealed record PlayerRating(RatedSkill[] Skills, int Charts, int Plays)
{
    public double Overall => Skills.Average(s => (double)s.Rating);

    internal static bool Valid(float[]? values) => values is { Length: 8 } && values[0] > 0 &&
        Array.TrueForAll(values, n => n is >= 0 and <= 100);

    // Each chart contributes at most once to each axis, even across rates and
    // star algorithms. Keep the actual score responsible for each personal best.
    public static PlayerRating? Read(IEnumerable<LocalScore> history, int keys, RatingCalculator? calculator,
        CancellationToken token)
    {
        if (calculator == null || keys is not (4 or 7)) return null;
        var charts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var peaks = new LocalScore?[7];
        var values = new List<float>();
        int plays = 0;
        foreach (var score in history)
        {
            token.ThrowIfCancellationRequested();
            if (score.Keys != keys || score.LegacySeven || !Valid(score.Ssr515)) continue;
            if (!charts.TryGetValue(score.Chart, out int start))
            {
                start = values.Count;
                charts.Add(score.Chart, start);
                for (int i = 0; i < 7; i++) values.Add(0);
            }
            plays++;
            for (int i = 0; i < 7; i++)
            {
                float value = score.Ssr515![i + 1];
                values[start + i] = Math.Max(value, values[start + i]);
                if (peaks[i] is not { } best || value > best.Ssr515![i + 1] ||
                    value == best.Ssr515![i + 1] && score.Played > best.Played) peaks[i] = score;
            }
        }
        if (plays == 0 || calculator.Aggregate(values.ToArray(), token) is not { Length: 7 } ratings ||
            !Array.TrueForAll(ratings, r => r is >= 0 and <= 100)) return null;
        var skills = new RatedSkill[7];
        for (int i = 0; i < 7; i++)
        {
            var best = peaks[i]!;
            skills[i] = new(SkillStats.NameFor((PatternSkill)(i + 1), keys), ratings[i],
                best.Ssr515![i + 1], best.Title ?? "", best.Accuracy);
        }
        return new(skills, charts.Count, plays);
    }
}
