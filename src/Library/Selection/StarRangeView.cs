namespace YokkoNeko.Library.Selection;

// The slider uses inclusive, two-decimal bounds. Other comparisons (including
// finer typed values that require tolerance) stay with SongTerm.MatchesNumber.
internal readonly record struct StarRange(double Low, double High)
{
    public static StarRange? From(SongTerm[] limits)
    {
        if (limits.Length == 0) return null;
        double low = double.NegativeInfinity, high = double.PositiveInfinity;
        foreach (ref readonly var limit in limits.AsSpan())
        {
            if (SongTerm.RoundStars(limit.Number) != limit.Number) return null;
            if (limit.Op == ">=") low = Math.Max(low, limit.Number);
            else if (limit.Op == "<=") high = Math.Min(high, limit.Number);
            else return null;
        }
        return new(low, high);
    }

    public bool Includes(double value)
    {
        double rounded = SongTerm.RoundStars(value);
        return rounded >= Low && rounded <= High;
    }
}

// Keep just the last completed slider result per algorithm. A fixed source
// also proves that all its difficulties have been checked, even as bounds move.
internal sealed class StarRangeView
{
    private sealed record Result(SongGroup[] Source, StarRange Range, SongGroup[] Matches);
    private Result? last;

    public bool Ready(SongGroup[] source) => Volatile.Read(ref last)?.Source == source;

    public SongGroup[] Filter(SongIndex index, SongStars stars, SongGroup[] source, StarRange range,
        bool sorted, CancellationToken token)
    {
        if (Volatile.Read(ref last) is { } previous && previous.Source == source && previous.Range == range)
            return previous.Matches;
        SongGroup[] matches;
        if (sorted)
        {
            // Unrated rows are always at the end, even for an open upper bound.
            int start = Bound(range.Low, false);
            int end = Bound(range.High, true);
            matches = end <= start ? [] : start == 0 && end == source.Length ? source : source[start..end];
        }
        else matches = RatedGroups.Filter(index, source, id => range.Includes(stars.Value(id) ?? double.NaN), token);
        token.ThrowIfCancellationRequested();
        Volatile.Write(ref last, new(source, range, matches));
        return matches;

        int Bound(double limit, bool upper)
        {
            int left = 0, right = source.Length;
            while (left < right)
            {
                int middle = left + (right - left) / 2;
                double value = SongTerm.RoundStars(stars.Value(source[middle].Charts[0]) ?? double.NaN);
                if (upper ? value <= limit : value < limit) left = middle + 1;
                else right = middle;
            }
            return left;
        }
    }
}
