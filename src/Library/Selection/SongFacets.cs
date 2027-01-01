namespace YokkoNeko.Library.Selection;

// The picker has a small, fixed set of chart formats, layouts and key counts.
// Test the same predicate as scalar search once per distinct value.
internal sealed class SongFacets(int blocks)
{
    private readonly Dictionary<int, ulong[]> widths = [];
    private readonly Dictionary<(string Format, bool Scratch), (IndexedChart Sample, ulong[] Bits)> layouts = [];

    public void Add(IndexedChart chart, int block, ulong bit)
    {
        int keys = chart.Metadata.Keys!.Value;
        if (!widths.TryGetValue(keys, out var width)) widths.Add(keys, width = new ulong[blocks]);
        width[block] |= bit;
        var key = (chart.FormatName, chart.Metadata.HasScratch);
        if (!layouts.TryGetValue(key, out var layout)) layouts.Add(key, layout = (chart, new ulong[blocks]));
        layout.Bits[block] |= bit;
    }

    public ulong[]? Width(int keys) => widths.GetValueOrDefault(keys);

    // A plain word such as "mani" or "7k" can already be proven by one
    // entire column. Other layouts may still match in the title, tags, etc.
    public ulong[]? ConfirmedText(string text)
    {
        foreach (var (layout, column) in layouts)
            if (layout.Format.Contains(text, StringComparison.OrdinalIgnoreCase)) return column.Bits;
        foreach (var (keys, column) in widths)
            if (SongText.Width(keys).Equals(text, StringComparison.OrdinalIgnoreCase)) return column;
        return null;
    }

    public void Intersect(SongTerm term, Span<ulong> bits)
    {
        if (term.Field == "keys")
        {
            foreach (var (keys, mask) in widths)
                if (!term.MatchesNumber(keys)) Exclude(bits, mask);
        }
        else
        {
            foreach (var (sample, mask) in layouts.Values)
                if (!term.Matches(sample)) Exclude(bits, mask);
        }
    }

    private static void Exclude(Span<ulong> bits, ulong[] mask)
    {
        for (int i = 0; i < bits.Length; i++) bits[i] &= ~mask[i];
    }
}
