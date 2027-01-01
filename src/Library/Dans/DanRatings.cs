using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

public static class DanRatings
{
    // A marathon has one real chart. Independent challenges have no shared
    // timeline, so their labelled average only covers the installed tracks.
    public static ChartDifficulty? Overall(DanEntry course, SongStars stars, CancellationToken token)
    {
        double sum = 0;
        StarAlgorithm? system = null;
        foreach (var track in course.Tracks)
        {
            token.ThrowIfCancellationRequested();
            int id = track.Index;
            if (stars.NeedsRating(id)) stars.Resolve(id, token);
            if (stars.Value(id) is not double value) return null;
            var actual = stars.Get(id)?.Difficulty.Algorithm ?? stars.Algorithm;
            if (system.HasValue && system != actual) return null;
            system = actual;
            sum += value;
        }
        return new ChartDifficulty { Stars = sum / course.Tracks.Length, Algorithm = system ?? stars.Algorithm };
    }

    public static SongStars ForMods(SongStars stars, ManiaModSet mods, SongStars? previous = null,
        bool manualScratch = false)
    {
        bool auto = stars.AutoScratch && !manualScratch;
        if (stars.Matches(stars.Algorithm, mods, auto)) return stars;
        if (previous != null && previous.Matches(stars.Algorithm, mods, auto)) return previous;
        return stars.WithOptions(stars.Algorithm, mods, auto);
    }

    public static ChartDifficulty?[] Calculate(DanEntry course, SongStars stars, ManiaModSet mods,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        stars = ForMods(stars, mods, manualScratch: course.Rules.Sequential);
        var results = new ChartDifficulty?[course.Songs.Length];
        if (course.Rules.SeparateFiles)
        {
            for (int i = 0; i < results.Length; i++)
            {
                int id = course.Tracks[i].Index;
                stars.Resolve(id, token);
                results[i] = stars.Get(id)?.Difficulty;
            }
            return results;
        }

        // A marathon's imported stars and cached MSD describe the whole file.
        // Reuse its arranged notes, but never publish a slice as a catalog rating.
        var chart = stars.Playables.Get(course.Tracks[0].Index, token);
        for (int i = 0; i < results.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var song = course.Songs[i];
            // DanSegments includes the last head. PracticeRange excludes its end.
            var range = new PracticeRange(Math.Max(0, song.StartMs), song.EndMs + 1, false);
            results[i] = ChartDifficulty.Calculate(range.Slice(chart), mods, token, stars.Algorithm, stars.Calculator);
        }
        return results;
    }
}
