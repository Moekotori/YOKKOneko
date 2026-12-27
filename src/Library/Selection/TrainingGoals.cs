using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record TrainingGoal(string Id, string Chart, int Keys, string Title, string Difficulty,
    double Rate, double Accuracy, int Priority, long Created)
{
    internal bool Valid => Id is { Length: > 0 } && Chart is { Length: > 0 } && Title != null && Difficulty != null &&
        Keys is > 0 and <= PlayChart.MaxLanes && Priority is >= 1 and <= 5 && Accuracy is > 0 and <= 1 &&
        Rate is >= ManiaModSet.MinimumFixedRate and <= ManiaModSet.MaximumFixedRate;

    internal bool Matches(int keys, double rate) => Keys == keys && Math.Abs(Rate - rate) < 1e-8;
}

public readonly record struct GoalProgress(TrainingGoal Goal, double? Best, long? Achieved)
{
    public double Remaining => Math.Max(0, Goal.Accuracy - (Best ?? 0));
}

// The shelves store only intentions. Completion and PB come from the same
// immutable local passes as accuracy search, including scores before creation.
public sealed class TrainingGoals(SongHistory history)
{
    public TrainingGoal? Find(string id) => history.Shelves.Goals.Find(g => g.Id == id);

    public static int Lanes(IndexedChart chart, bool autoScratch)
    {
        var layout = chart.Metadata.Bms(autoScratch);
        return layout == default ? chart.Metadata.PlayKeys : layout.Lanes;
    }

    public static TrainingGoal Draft(IndexedChart chart, bool autoScratch, double rate)
    {
        var meta = chart.Metadata;
        return new("", SongHistory.Identity(chart), Lanes(chart, autoScratch),
            string.IsNullOrWhiteSpace(meta.TitleUnicode) ? meta.Title : meta.TitleUnicode, meta.Difficulty,
            rate, .97, 3, 0);
    }

    // Edits retain the exact difficulty even if the current library changed.
    public bool Store(TrainingGoal draft, double rate, double accuracy, int priority)
    {
        var goals = history.Shelves.Goals;
        bool add = draft.Id == "";
        if (!add && Find(draft.Id) != draft) return false;
        var next = draft with { Rate = rate, Accuracy = accuracy, Priority = priority };
        if (add) next = next with { Id = Guid.NewGuid().ToString("N"), Created = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        if (!next.Valid || goals.Any(g => g.Id != next.Id && g.Chart == next.Chart &&
            g.Matches(next.Keys, rate) && Math.Abs(g.Accuracy - accuracy) < 1e-9)) return false;
        history.SaveGoals(add ? goals.Add(next) : goals.Replace(draft, next));
        return true;
    }

    public bool Remove(string id)
    {
        if (Find(id) is not { } goal) return false;
        history.SaveGoals(history.Shelves.Goals.Remove(goal));
        return true;
    }

    // Resolve on the preparation worker, including a retry from the results screen.
    public double? NextTarget(string chart, int keys, double rate)
    {
        var matching = history.Shelves.Goals.Where(g => g.Chart == chart && g.Matches(keys, rate))
            .OrderBy(g => g.Priority).ThenBy(g => g.Accuracy).ToArray();
        if (matching.Length == 0) return null;
        double best = 0;
        foreach (var pass in history.Snapshot(chart))
            if (pass.Keys == keys && pass.PlaybackRate() is double r && Math.Abs(rate - r) < 1e-8)
                best = Math.Max(best, pass.Accuracy);
        return matching.FirstOrDefault(g => g.Accuracy > best)?.Accuracy ?? matching.Max(g => g.Accuracy);
    }

    // Called once before the result is inserted. Reporting one highest newly
    // achieved threshold does not hide the other completions in the list.
    public double Reached(LocalScore pass)
    {
        var goals = history.Shelves.Goals;
        if (goals.IsEmpty || pass.PlaybackRate() is not double rate) return 0;
        double target = 0;
        foreach (var g in goals)
            if (pass.Chart == g.Chart && g.Matches(pass.Keys, rate) && pass.Accuracy >= g.Accuracy)
                target = Math.Max(target, g.Accuracy);
        if (target == 0) return 0;
        foreach (var old in history.For(pass.Chart))
            if (old.Keys == pass.Keys && old.Accuracy >= target && old.PlaybackRate() is double r &&
                Math.Abs(r - rate) < 1e-8) return 0;
        return target;
    }

    public GoalProgress[] Read(CancellationToken token = default)
    {
        var goals = history.Shelves.Goals;
        var progress = new List<GoalProgress>(goals.Count);
        foreach (var group in goals.GroupBy(g => g.Chart))
        {
            token.ThrowIfCancellationRequested();
            var rows = history.Snapshot(group.Key);
            var local = group.Select(g => new GoalProgress(g, null, null)).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                if ((i & 255) == 0) token.ThrowIfCancellationRequested();
                var score = rows[i];
                if (score.PlaybackRate() is not double rate) continue;
                for (int j = 0; j < local.Length; j++)
                {
                    ref var status = ref local[j];
                    if (!status.Goal.Matches(score.Keys, rate)) continue;
                    long? date = status.Achieved;
                    if (score.Accuracy >= status.Goal.Accuracy && (!date.HasValue || score.Played < date))
                        date = score.Played;
                    status = status with { Best = Math.Max(status.Best ?? 0, score.Accuracy), Achieved = date };
                }
            }
            progress.AddRange(local);
        }
        return progress.OrderBy(x => x.Achieved.HasValue).ThenBy(x => x.Goal.Priority)
            .ThenBy(x => x.Remaining).ThenByDescending(x => x.Goal.Created).ToArray();
    }

    public static int Locate(IndexedChart[] charts, bool autoScratch, TrainingGoal goal, CancellationToken token)
    {
        int index = SongHistory.Find(charts, goal.Chart, token);
        return index >= 0 && Lanes(charts[index], autoScratch) == goal.Keys ? index : -1;
    }
}
