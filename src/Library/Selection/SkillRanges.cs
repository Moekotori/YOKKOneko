using System.Globalization;
using System.Numerics;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Library.Selection;

// The form is another editor for the search expression. Don't keep a second
// set of filter settings, or discard unrelated quoted metadata.
public static class SkillRanges
{
    private static readonly string[] Names =
        ["msd", "stream", "jumpstream", "handstream", "stamina", "jack", "chordjack", "technical", "rate", "acc"];

    internal static int Index(string field) => Array.IndexOf(Names, field);

    internal static string Normalize(string field)
    {
        if (field is "accuracy" or "pb") return "acc";
        if (field.StartsWith("msd.", StringComparison.Ordinal)) field = field[4..];
        int mask = PatternTags.Parse(field);
        return mask > 1 ? Names[BitOperations.TrailingZeroCount(mask)] : field;
    }

    // Lower and upper inclusive bounds. -1 means blank. Exact, open and
    // excluded values typed by hand survive edits to a different field.
    public static double[] Read(string query) => Read(SongTerm.Split(query));

    private static double[] Read(SongTerm[] terms)
    {
        var values = Enumerable.Repeat(-1d, Names.Length * 2).ToArray();
        foreach (var term in terms)
        {
            int at = Index(term.Field) * 2;
            if (at < 0 || term.Op == "!=") continue;
            if (term.Op[0] != '<') values[at] = Math.Max(term.Number, values[at]);
            if (term.Op[0] != '>' && (values[at + 1] < 0 || term.Number < values[at + 1])) values[at + 1] = term.Number;
        }
        return values;
    }

    public static int InvalidRange(double[] values)
    {
        if (values.Length != Names.Length * 2) return 0;
        for (int i = 0; i < Names.Length; i++)
        {
            double lo = values[2 * i], hi = values[2 * i + 1];
            bool Valid(double x) => x == -1 || (Names[i] == "rate"
                ? x is >= ManiaModSet.MinimumFixedRate and <= ManiaModSet.MaximumFixedRate
                : x is >= 0 and <= 100);
            if (!Valid(lo) || !Valid(hi) || hi >= 0 && lo > hi) return i;
        }
        return -1;
    }

    public static string Edit(string query, double[] values, bool clear = false)
    {
        if (!clear && InvalidRange(values) >= 0) return query;
        var terms = SongTerm.Split(query);
        var before = Read(terms);
        bool Edited(int i) => i >= 0 && (clear || values[i * 2] != before[i * 2] || values[i * 2 + 1] != before[i * 2 + 1]);
        var kept = terms.Where(t => !Edited(Index(t.Field)))
            .Select(t => t.Text.Any(char.IsWhiteSpace) ? $"\"{t.Text}\"" : t.Text).ToList();
        for (int i = 0; !clear && i < Names.Length; i++)
        {
            if (!Edited(i)) continue;
            double lo = values[i * 2], hi = values[i * 2 + 1];
            void Add(string op, double value) => kept.Add(Names[i] + op + value.ToString("R", CultureInfo.InvariantCulture));
            if (lo >= 0 && lo == hi) Add("=", lo);
            else
            {
                if (lo >= 0) Add(">=", lo);
                if (hi >= 0) Add("<=", hi);
            }
        }
        return string.Join(' ', kept);
    }
}
