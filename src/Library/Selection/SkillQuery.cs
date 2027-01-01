using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Every numerical axis, optional pattern and PB must agree at ONE rate.
// Each difficulty has one writer. Partial pages expose completed matches.
internal sealed class SkillQuery
{
    private readonly SongIndex index;
    private readonly SongStars stars;
    private readonly SongHistory history;
    private readonly SongTerm[] speeds, accuracy, patterns;
    private readonly (SongTerm Limit, int Axis)[] axes;
    private readonly double[] rates;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> matches = new();
    private readonly double current;

    internal static bool Handles(SongTerm term) => term.Field == "pattern" || SkillRanges.Index(term.Field) >= 0;

    public SkillQuery(SongIndex index, SongStars stars, SongHistory history, SongTerm[] limits)
    {
        (this.index, this.stars, this.history) = (index, stars, history);
        current = stars.Mods.PlaybackRate;
        speeds = limits.Where(t => t.Field == "rate").ToArray();
        accuracy = limits.Where(t => t.Field == "acc").ToArray();
        patterns = limits.Where(t => t.Field == "pattern").ToArray();
        axes = limits.Select(t => (t, SkillRanges.Index(t.Field))).Where(p => p.Item2 is >= 0 and < 8).ToArray();
        // Include both exact bounds and the active BPM-derived rate between ticks.
        rates = speeds.Length == 0 ? [current] :
            Nearest(Enumerable.Range(2, 59).Select(i => i / 20d).Append(current)
                .Concat(speeds.Select(t => t.Number)).Where(Allowed).Distinct()).ToArray();
    }

    private bool Allowed(double rate) => rate is >= ManiaModSet.MinimumFixedRate and <= ManiaModSet.MaximumFixedRate &&
        (speeds.Length == 0 ? Math.Abs(rate - current) < 1e-8 : speeds.All(t => t.MatchesNumber(rate)));

    private IOrderedEnumerable<double> Nearest(IEnumerable<double> candidates) =>
        candidates.OrderBy(x => Math.Abs(x - current)).ThenByDescending(x => x);

    private IEnumerable<double> PlayedRates(int id)
    {
        var chart = index.Charts[id];
        var layout = chart.Metadata.Bms(stars.AutoScratch);
        int keys = layout == default ? chart.Metadata.PlayKeys : layout.Lanes;
        var best = new Dictionary<double, double>();
        foreach (var score in history.Snapshot(SongHistory.Identity(chart)))
        {
            if (score.Keys != keys || score.PlaybackRate() is not double rate || !Allowed(rate)) continue;
            best[rate] = Math.Max(best.GetValueOrDefault(rate), score.Accuracy * 100);
        }
        return Nearest(best.Where(p => accuracy.All(t => t.MatchesNumber(p.Value))).Select(p => p.Key));
    }

    public void Resolve(int id, CancellationToken token)
    {
        if (stars.Mods.HasDynamicRate && (accuracy.Length > 0 || speeds.Length > 0)) return;
        if (axes.Length > 0 && (stars.Calculator == null || index.Charts[id].Metadata.PlayKeys is not (4 or 7))) return;
        PatternRows? rows = null;
        try
        {
            foreach (double rate in accuracy.Length == 0 ? rates : PlayedRates(id))
            {
                token.ThrowIfCancellationRequested();
                if (axes.Length != 0 || patterns.Length != 0)
                {
                    var pattern = stars.Skills.Analyze(id, rate, ref rows, token);
                    if (!Matches(pattern)) continue;
                }
                matches.TryAdd(id, rate);
                return;
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException or FormatException
            or OverflowException or ArgumentException) { /* A missing chart cannot satisfy a numerical limit. */ }
    }

    private bool Matches(ChartPattern pattern)
    {
        foreach (var (limit, axis) in axes)
            if (pattern.Msd == null || !limit.MatchesNumber(Math.Round(pattern.Msd[axis], 2))) return false;
        foreach (var term in patterns)
            if (!PatternTags.MatchesMask(PatternTags.Mask(pattern), term)) return false;
        return true;
    }

    public bool Accepted(int id) => matches.ContainsKey(id);
    public IReadOnlyDictionary<int, double>? Snapshot() => speeds.Length == 0 ? null : new Dictionary<int, double>(matches.ToArray());
}
