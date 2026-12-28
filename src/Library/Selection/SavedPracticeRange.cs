using System.Collections.Immutable;

namespace YokkoNeko.Library.Selection;

// Absolute chart milliseconds. The end is exclusive, as in the practice launch request.
public readonly record struct SavedPracticeRange(int From, int To, string Name = "")
{
    internal bool Valid => From >= 0 && To > From && To <= 86_400_001;

    internal SavedPracticeRange Normalize() => this with { Name = Name?.Trim() ?? "" };

    internal static ImmutableDictionary<string, ImmutableList<SavedPracticeRange>> Restore(
        ImmutableDictionary<string, ImmutableList<SavedPracticeRange>>? saved) =>
        (saved ?? ImmutableDictionary<string, ImmutableList<SavedPracticeRange>>.Empty)
            .Where(pair => pair.Value is { Count: > 0 })
            .ToImmutableDictionary(pair => pair.Key,
                pair => pair.Value.Where(range => range.Valid)
                    .DistinctBy(range => (range.From, range.To)).Select(range => range.Normalize()).ToImmutableList());
}
