using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Extra rates are local to the current transformed index. Do not create a
// SongStars (and its entire set of per-chart arrays) for each speed.
internal sealed class SkillProjection(SongStars stars, PlayableCache playables, ManiaModSet mods)
{
    private const int Capacity = 8192;
    private readonly Dictionary<(int Id, float Rate), ChartPattern> saved = [];
    private readonly Queue<(int Id, float Rate)> order = [];

    public ChartPattern Analyze(int id, double rate, ref PatternRows? rows, CancellationToken token)
    {
        var key = (id, (float)rate);
        lock (saved)
            if (saved.TryGetValue(key, out var known)) return known;

        bool active = rate == mods.PlaybackRate;
        if (active && stars.PatternFor(id) is { } recent) return recent;
        rows ??= ChartDifficulty.Analyze(playables.Get(id, token), mods, token, StarAlgorithm.Neko).Rows;
        var view = mods.HasDynamicRate ? rows : rows.AtRate(rate);
        var calculate = active ? stars.CalculatorFor(id) : stars.Calculator;
        var result = ChartPattern.Estimate(view, calculate?.Invoke(view, token));
        token.ThrowIfCancellationRequested();
        if (active) stars.Tags.Remember(id, result);
        lock (saved)
        {
            if (saved.TryAdd(key, result))
            {
                order.Enqueue(key);
                if (order.Count > Capacity) saved.Remove(order.Dequeue());
            }
        }
        return result;
    }
}
