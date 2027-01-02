using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// A speed edit changes the visible ratings, not the list the player picked from.
// Keep at most one previous projection, including across a return from gameplay.
public sealed class SongRatingSelection(SongStars initial)
{
    private readonly record struct Filter(string Text, int Keys, int Shelf, int Order, int Pack, int Kind);
    private Filter last;
    private SongStars? filtered;
    public SongStars Visible { get; private set; } = initial;
    public ManiaModSet ActiveMods => Visible.Mods;

    public SongStars ForFilter(string text, int keys, int shelf, int order, int pack, int kind)
    {
        var next = new Filter(text, keys, shelf, order, pack, kind);
        if (filtered != null && last == next) return filtered;
        last = next;
        return filtered = Visible;
    }

    public void ClearFilter()
    {
        filtered = null;
        last = default;
    }

    // The caller only needs to restart the query when its rating inputs change.
    public bool Update(StarAlgorithm algorithm, ManiaModSet mods, bool scratch, MsdCalculator? calculator)
    {
        bool rateOnly = Visible.Algorithm == algorithm && Visible.AutoScratch == scratch &&
            Visible.Calculator == calculator && WithoutRate(ActiveMods).Equals(WithoutRate(mods));
        if (!rateOnly) ClearFilter();
        Visible = filtered != null && filtered.Matches(algorithm, mods, scratch)
            ? filtered : Visible.WithOptions(algorithm, mods, scratch, calculator);
        return !rateOnly;
    }

    private static ManiaModSet WithoutRate(ManiaModSet mods) =>
        mods.PlaybackRateMod is { } rate ? mods.With(rate, false) : mods;
}
