using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// One small result per visited course. Keep only the most recent Mod choice
// for each course. Different BMS grades may start on the same chart.
internal sealed class DanPageRatings
{
    private readonly Dictionary<int, (ManiaModSet Mods, ChartDifficulty? Rating)> cache = [];
    private readonly List<(int Index, DanEntry Course, ManiaModSet Mods)> missing = [];
    private CancellationTokenSource? pending;

    public void Cancel()
    {
        pending?.Cancel();
        missing.Clear();
    }

    public void Clear()
    {
        Cancel();
        cache.Clear();
    }

    public bool TryRead(int index, DanEntry course, ManiaModSet mods, bool focused, out ChartDifficulty? rating)
    {
        if (cache.TryGetValue(index, out var saved) && saved.Mods.Equals(mods))
        {
            rating = saved.Rating;
            return true;
        }
        if (focused) missing.Insert(0, (index, course, mods));
        else missing.Add((index, course, mods));
        rating = null;
        return false;
    }

    public async void Load(SongStars stars, Action<int, ChartDifficulty?> publish)
    {
        if (missing.Count == 0) return;
        using var job = pending = new();
        var page = missing.ToArray();
        try
        {
            await Task.Delay(90, job.Token);
            var projection = stars;
            foreach (var (index, course, mods) in page)
            {
                ChartDifficulty? rating;
                try
                {
                    rating = await Task.Run(() =>
                    {
                        projection = DanRatings.ForMods(stars, mods, projection, course.Rules.Sequential);
                        return DanRatings.Overall(course, projection, job.Token);
                    }, job.Token);
                }
                catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
                {
                    IssueLog.Warn(ex);
                    rating = null;
                }
                job.Token.ThrowIfCancellationRequested();
                cache[index] = (mods, rating);
                publish(index, rating);
            }
        }
        catch (OperationCanceledException) when (job.IsCancellationRequested) { }
        finally { if (pending == job) pending = null; }
    }
}
