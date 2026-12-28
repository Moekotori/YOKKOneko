using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record SongSuggestion(int Index, double Rate, string Reason, string Pattern,
    double? Accuracy, double? PlayedRate);

// Compare only one layout and difficulty system. Shortlist on metadata first so
// opening the sheet never entails parsing an entire unanalysed library.
public sealed class SongSuggestions(IndexedChart[] charts, SongGroup[] groups, SongStars stars, LocalScore[] scores)
{
    public SongSuggestion[] Read(int current, CancellationToken token, IReadOnlySet<int>? previousPicks = null)
    {
        int keys = Lanes(current);
        if (keys is not (4 or 7) || stars.Mods.HasDynamicRate) return [];
        var history = scores.Where(s => s.Keys == keys).OrderBy(s => s.Played).ToArray();
        var latest = history.Where(s => s.PlaybackRate() is > 0 and <= 3)
            .Reverse().DistinctBy(s => s.Chart).ToDictionary(s => s.Chart);
        var weak = SkillStats.Read(history, keys, stars.Algorithm).LastOrDefault(s => s.Highlight < 0)?.Name ?? "";
        int focus = PatternTags.Parse(weak);
        // Trend weights each difficulty by accuracy squared. Estimate a 96% chart.
        double level = PlayerStats.Trend(history, keys, stars.Algorithm).LastOrDefault() / (.96 * .96);
        double reference = level > 0 ? level : stars.Value(current) ?? 0;
        bool manual = charts[current].Metadata.Bms(stars.AutoScratch).Manual;
        var close = new PriorityQueue<int, double>();
        var prior = new PriorityQueue<int, long>();
        var sample = new List<int>(12);
        int seen = 0;
        foreach (var group in groups)
        foreach (int id in group.Charts)
        {
            token.ThrowIfCancellationRequested();
            if (Lanes(id) != keys || charts[id].Metadata.Bms(stars.AutoScratch).Manual != manual) continue;
            if (reference > 0 && stars.Value(id) is > 0 and var value)
            {
                close.Enqueue(id, -Math.Abs(value - reference));
                if (close.Count > 14) close.Dequeue();
            }
            if (latest.Count > 0 && latest.TryGetValue(SongHistory.Identity(charts[id]), out var old))
            {
                bool match = focus != 0 && (weak == "LN" ? old.HoldRatio >= SkillStats.LongNoteRatio :
                    old.Pattern.HasValue && SkillStats.NameFor(old.Pattern.Value, keys) == weak);
                prior.Enqueue(id, match ? long.MaxValue : old.Played);
                if (prior.Count > 6) prior.Dequeue();
            }
            int slot = Random.Shared.Next(++seen);
            if (sample.Count < 12) sample.Add(id);
            else if (slot < 12) sample[slot] = id;
        }

        var candidates = new List<(SongSuggestion Pick, double Distance)>();
        var identities = new HashSet<string>();
        foreach (int id in prior.UnorderedItems.Select(x => x.Element)
                     .Concat(close.UnorderedItems.Select(x => x.Element)).Concat(sample).Distinct())
        {
            token.ThrowIfCancellationRequested();
            string identity = SongHistory.Identity(charts[id]);
            if (!identities.Add(identity)) continue;
            stars.Resolve(id, token);
            if (stars.Get(id) is not { } rating) continue;
            latest.TryGetValue(identity, out var last);
            double value = rating.Difficulty.Algorithm == stars.Algorithm ? rating.Difficulty.Stars : 0;
            double distance = reference > 0 && value > 0 ? Math.Abs(value / reference - 1) : 1;
            double speed = stars.Mods.PlaybackRate;
            double? playedRate = last?.PlaybackRate();
            if (playedRate is double previous)
                speed = previous + (last!.Accuracy >= .98 ? .05 : last.Accuracy < .93 ? -.05 : 0);
            else if (level > 0 && value > 0)
                speed = Math.Round(speed * Math.Clamp(level / value, .85, 1.15) * 20) / 20;
            speed = Math.Clamp(speed, ManiaModSet.MinimumFixedRate, ManiaModSet.MaximumFixedRate);

            string reason = last != null ? "revisit" : level > 0 && distance <= .2 ? "level" : "discover";
            if (focus != 0)
            {
                PatternRows? rows = null;
                try
                {
                    var pattern = stars.Skills.Analyze(id, speed, ref rows, token);
                    if ((PatternTags.Mask(pattern) & focus) != 0) reason = "weak";
                }
                catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException
                    or FormatException or ArgumentException or OverflowException) { continue; }
            }
            candidates.Add((new(id, speed, reason, reason == "weak" ? weak : "",
                last?.Accuracy, playedRate), distance + (id == current ? .25 : 0) +
                    (previousPicks?.Contains(id) == true ? .35 : 0)));
        }

        // Keep room for new songs even with many previous attempts.
        var ranked = candidates.OrderBy(c => c.Distance).Select(c => c.Pick).ToArray();
        return ranked.GroupBy(c => c.Reason).OrderBy(g => g.Key == "weak" ? 0 : 1)
            .Select(g => g.First()).Concat(ranked).DistinctBy(c => c.Index).Take(6).ToArray();
    }

    private int Lanes(int id)
    {
        var m = charts[id].Metadata;
        var layout = m.Bms(stars.AutoScratch);
        return layout == default ? m.PlayKeys : layout.Lanes;
    }
}
