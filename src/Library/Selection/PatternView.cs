namespace YokkoNeko.Library.Selection;

// Keep only one completed filter on a fixed browse view. Recovery of an
// unreadable chart or a fresh analysis can change even a completed result.
internal sealed class PatternView
{
    private sealed record Result(SongGroup[] Source, int Bit, int Revision, SongGroup[] Matches);
    private Result? last;

    public SongGroup[]? Cached(SongGroup[] source, int bit, PatternTags tags) =>
        Volatile.Read(ref last) is { } view && view.Source == source && view.Bit == bit &&
        view.Revision == tags.Revision ? view.Matches : null;

    public SongGroup[] Filter(SongIndex index, SongGroup[] source, int bit, PatternTags tags, bool remember,
        CancellationToken token)
    {
        int version = tags.Revision;
        var matches = RatedGroups.Filter(index, source, id => tags.Contains(id, bit), token);
        if (remember) Volatile.Write(ref last, new(source, bit, version, matches));
        return matches;
    }
}
