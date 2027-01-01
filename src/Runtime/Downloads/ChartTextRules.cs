namespace YokkoNeko.Runtime.Downloads;

// A space combines conditions. A pipe offers alternatives inside one field.
// Only a positive, unambiguous keyword may be sent to a remote search engine.
public sealed class ChartTextRules : IEquatable<ChartTextRules>
{
    internal sealed record Rule(string Original, string Field, bool Exclude, bool Exact, string[] Values)
    {
        public bool Matches(string? text, string? alternate = null)
        {
            foreach (var value in Values)
                if (Test(text, value) || Test(alternate, value)) return true;
            return false;
        }

        private bool Test(string? text, string value) => text != null && (Exact
            ? text.Equals(value, StringComparison.OrdinalIgnoreCase)
            : text.Contains(value, StringComparison.OrdinalIgnoreCase));
    }

    public static readonly ChartTextRules Empty = new([]);
    private readonly Rule[] rules;
    public string Expression { get; }
    public string Keyword { get; }
    public bool HasDifficulty { get; }
    public int Count => rules.Length;

    internal ChartTextRules(List<Rule> parsed)
    {
        rules = parsed.ToArray();
        Expression = string.Join(' ', rules.Select(r => r.Original));
        HasDifficulty = rules.Any(r => r.Field == "diff");
        Keyword = rules.FirstOrDefault(r => !r.Exclude && r.Values.Length == 1 &&
            r.Field is "title" or "artist" or "mapper" or "any")?.Values[0] ?? "";
    }

    internal static bool TryRead(string word, string field, string op, string value, out Rule? rule)
    {
        rule = null;
        if (field is not ("title" or "artist" or "mapper" or "diff" or "tag" or "source" or "genre" or "any"))
            return false;
        if (op is not ("=" or "==" or "!=") || value.Length == 0 || value.Contains("://")) return true;
        // Quoting also protects a literal pipe in a name.
        List<string> values = [];
        bool quoted = false;
        int first = 0;
        for (int i = 0; i <= value.Length; i++)
        {
            if (i < value.Length && value[i] == '"') quoted = !quoted;
            if (i < value.Length && (value[i] != '|' || quoted)) continue;
            string part = value[first..i].Replace("\"", "").Trim();
            if (quoted || part.Length == 0 || values.Count >= 16) return true;
            values.Add(part);
            first = i + 1;
        }
        rule = new(word, field, op == "!=", op == "==", values.ToArray());
        return true;
    }

    public bool MatchesDifficulty(string name, string label)
    {
        foreach (var rule in rules)
            if (rule.Field == "diff" && rule.Matches(name, label) == rule.Exclude) return false;
        return true;
    }

    public bool MatchesPackTitle(string title)
    {
        foreach (var rule in rules)
            if (rule.Matches(title) == rule.Exclude) return false;
        return true;
    }

    public bool Matches(ChartOffer item)
    {
        if (item.Format == Core.ChartFormat.Etterna) return MatchesPackTitle(item.Title);
        foreach (var rule in rules)
        {
            if (rule.Field == "diff") continue;
            bool match = rule.Field switch
            {
                "title" => rule.Matches(item.Title, item.AlternateTitle),
                "artist" => rule.Matches(item.Artist, item.AlternateArtist),
                "mapper" or "genre" => rule.Matches(item.Credit),
                "tag" => rule.Matches(item.Tags),
                "source" => rule.Matches(item.Origin),
                _ => rule.Matches(item.Title, item.AlternateTitle) || rule.Matches(item.Artist, item.AlternateArtist)
                    || rule.Matches(item.Credit, item.PackTag) || rule.Matches(item.Tags, item.Origin)
            };
            if (match == rule.Exclude) return false;
        }
        return true;
    }

    public bool Equals(ChartTextRules? other) => other != null && Expression == other.Expression;
    public override bool Equals(object? obj) => obj is ChartTextRules other && Equals(other);
    public override int GetHashCode() => Expression.GetHashCode(StringComparison.Ordinal);
}
