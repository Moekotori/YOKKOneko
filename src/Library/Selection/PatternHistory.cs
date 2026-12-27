using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Recover missing pattern tags for a bounded number of recent, verifiable
// plays. This only enriches the profile view, never rewrites older scores.
public static class PatternHistory
{
    public static LocalScore[] Resolve(IEnumerable<LocalScore> scores, IndexedChart[] charts, StarAlgorithm algorithm,
        MsdCalculator? calculator, CancellationToken token, RatingCalculator? rating = null)
    {
        var rows = scores.Where(s => s.Keys is 4 or 7 && (rating != null || s.StarSystem == algorithm && s.Difficulty > 0))
            .OrderByDescending(s => s.Played).ToArray();
        if (charts.Length == 0) return rows;
        bool NeedsPattern(LocalScore score) => score.StarSystem == algorithm &&
            (score.Pattern == null && score.Difficulty > 0 || score.LegacySeven && calculator != null &&
                (score.Difficulty > 0 || algorithm == StarAlgorithm.Etterna));
        var available = rows.Where(s => s.Configuration != null && s.Fingerprint != null).ToArray();
        var pending = available.Where(NeedsPattern)
            .GroupBy(s => s.Keys).SelectMany(g => g.Select(s => (s.Chart, s.Fingerprint, s.Keys)).Distinct().Take(16)).ToHashSet();
        // Limit legacy SSR recovery separately. Sorting by score first within a
        // projection keeps repeated attempts from filling the entire budget.
        var recover = available.Where(s => rating != null && (s.Ssr515 == null || s.LegacySeven) && s.Accuracy > 0)
            .GroupBy(s => s.Keys).SelectMany(group => group.GroupBy(s => (s.Chart, s.Fingerprint, s.Keys)).Take(16))
            .ToDictionary(group => group.Key, group => group.MaxBy(s => s.Accuracy)!);
        pending.UnionWith(recover.Keys);
        if (pending.Count == 0) return rows;
        var wanted = pending.Select(p => p.Chart).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sources = new Dictionary<string, IndexedChart>(StringComparer.OrdinalIgnoreCase);
        foreach (var chart in charts)
        {
            token.ThrowIfCancellationRequested();
            var identity = SongHistory.Identity(chart);
            if (wanted.Remove(identity)) sources[identity] = chart;
            if (wanted.Count == 0) break;
        }
        var resolved = new Dictionary<(string Chart, string? Fingerprint, int Keys), (ChartPattern Pattern, float[]? Ssr)>();
        for (int i = 0; i < rows.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var score = rows[i];
            var key = (score.Chart, score.Fingerprint, score.Keys);
            if (score.Configuration == null || !sources.TryGetValue(score.Chart, out var chart))
                continue;
            recover.TryGetValue(key, out var target);
            if (pending.Remove(key))
            {
                try
                {
                    var mods = ManiaModConfigurationCodec.Restore(score.Configuration);
                    if (mods.Fingerprint != score.Fingerprint || mods.IsAutomation) continue;
                    bool automatic = chart.Metadata.HasScratch && score.Keys != chart.Metadata.LaneCount;
                    var raw = PlayFiles.ReadNotes(chart, token, automatic);
                    if (raw.Keys != score.Keys) continue;
                    var playable = ManiaBeatmapModTransformer.Apply(raw, mods);
                    resolved[key] = Evaluate(playable, mods, target?.Accuracy ?? 0, calculator, rating, token);
                }
                catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException or FormatException
                    or ArgumentException or OverflowException or NotSupportedException) { continue; }
            }
            if (!resolved.TryGetValue(key, out var result)) continue;
            if (NeedsPattern(score))
                rows[i] = score with
                {
                    Pattern = result.Pattern.Primary,
                    HoldRatio = result.Pattern.HoldRatio,
                    // Centre-heavy plays previously had no MSD. Keep the
                    // recovered label and its difficulty on the same scale.
                    Difficulty = score.LegacySeven && score.StarSystem == StarAlgorithm.Etterna && result.Pattern.Msd is { } msd
                        ? Math.Round(msd[0], 2) : score.Difficulty
                };
            if (ReferenceEquals(score, target))
                rows[i] = rows[i] with
                {
                    Ssr515 = result.Ssr,
                    ThumbRevision = score.Keys == 7 ? LocalScore.SharedThumbRevision : 0
                };
        }
        return rows;
    }

    public static ChartPattern Measure(PlayChart chart, ManiaModSet mods, MsdCalculator? calc, CancellationToken token)
    {
        if ((chart.Bms == default ? chart.Keys : chart.Bms.Keys) is not (4 or 7)) return default;
        return ChartDifficulty.Analyze(chart, mods, token, StarAlgorithm.Neko, calc).Pattern;
    }

    public static (ChartPattern Pattern, float[]? Ssr) Evaluate(PlayChart chart, ManiaModSet mods, double accuracy,
        MsdCalculator? calc, RatingCalculator? rating, CancellationToken token, ChartPattern? prepared = null)
    {
        if (chart.Keys is not (4 or 7) || mods.IsAutomation) return default;
        if (rating == null || mods.HasAdaptiveSpeed || accuracy is not (> 0 and <= 1))
            return (prepared ?? Measure(chart, mods, calc, token), null);
        var measured = ChartDifficulty.Analyze(chart, mods, token, StarAlgorithm.Neko, prepared == null ? calc : null);
        var ssr = rating.Score(measured.Rows, accuracy, token);
        return (prepared ?? measured.Pattern, PlayerRating.Valid(ssr) ? ssr : null);
    }
}
