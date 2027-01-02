using System.Text.RegularExpressions;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Some mania packs use a handful of notes to reserve a marathon difficulty.
// Match the instruction on the difficulty only, never a song title or a zero star rating.
internal static class SongPlaceholders
{
    private static readonly Regex Delete = new(
        @"^[\W_]*(?:(?:marathon|\d+k?)[\W_]+)?delete(?=$|[\W_]|(?:upon|after)download\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool[]? Find(IndexedChart[] charts, CancellationToken token)
    {
        bool[]? hidden = null;
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            if (charts[i].Metadata is { Format: ChartFormat.OsuMania, NoteCount: <= 20 } m &&
                Delete.IsMatch(m.Difficulty))
                (hidden ??= new bool[charts.Length])[i] = true;
        }
        return hidden;
    }

    public static bool Requested(SongTerm[] terms) => Array.Exists(terms, static term =>
        term.Op is "=" or "==" && (term.Field == "id" ||
        term.Field == "diff" && term.ValueText!.Contains("delete", StringComparison.OrdinalIgnoreCase)));
}
