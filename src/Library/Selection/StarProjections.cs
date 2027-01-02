using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Scoped to one index, Mod set, scratch layout and calculator. Only the three
// selectable algorithms get slots, even when queries and the picker race.
internal sealed class StarProjections
{
    private SongStars? sunny, osu, etterna;

    public StarProjections(SongStars initial) => Slot(initial.Algorithm) = initial;

    public SongStars? Etterna => Volatile.Read(ref etterna);

    public SongStars GetOrAdd(StarAlgorithm algorithm, Func<SongStars> create) =>
        LazyInitializer.EnsureInitialized(ref Slot(algorithm), create);

    private ref SongStars? Slot(StarAlgorithm algorithm)
    {
        if (algorithm == StarAlgorithm.Sunny) return ref sunny;
        if (algorithm == StarAlgorithm.Etterna) return ref etterna;
        return ref osu;
    }
}
