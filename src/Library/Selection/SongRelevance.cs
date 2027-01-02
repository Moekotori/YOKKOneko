using System.Buffers;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Rank only the surviving difficulties. Keep the existing order within each tier
// and never reorder an array owned by the browse cache.
internal static class SongRelevance
{
    private enum Tier : byte { Title, Prefix, Partial, Artist, TitleAndCredit, Chart, Words, Source, Other }
    private const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    public static string[] Keywords(SongTerm[] terms) => terms.Length == 0 ? [] :
        terms.Where(IsKeyword).Select(t => t.Text).ToArray();

    public static SongPage Rank(SongIndex index, SongPage page, string[] words, CancellationToken token)
    {
        var songs = page.Groups;
        if (words.Length == 0 || songs.Length < 2) return page;
        string phrase = string.Join(' ', words);
        var ranks = ArrayPool<byte>.Shared.Rent(songs.Length);
        try
        {
            Span<int> counts = stackalloc int[(int)Tier.Other + 1];
            counts.Clear();
            for (int i = 0; i < songs.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var best = Tier.Other;
                foreach (int id in songs[i].Charts)
                {
                    var rank = Match(index.Charts[id].Metadata, phrase, words);
                    if (rank < best) best = rank;
                    if (best == Tier.Title) break;
                }
                ranks[i] = (byte)best;
                counts[(int)best]++;
            }

            int first = 0, offset = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                int size = counts[i];
                if (size == songs.Length) return page;
                if (first == 0) first = size;
                counts[i] = offset;
                offset += size;
            }
            var sorted = new SongGroup[songs.Length];
            for (int i = 0; i < songs.Length; i++) sorted[counts[ranks[i]]++] = songs[i];
            return page with { Groups = sorted, BestMatchCount = first };
        }
        finally { ArrayPool<byte>.Shared.Return(ranks); }
    }

    private static bool IsKeyword(SongTerm term) => term.Plain &&
        !(term.Text.Length is 2 or 3 && term.Text[^1] is 'k' or 'K' &&
          int.TryParse(term.Text.AsSpan(0, term.Text.Length - 1), out int keys) &&
          SongText.Width(keys).Equals(term.Text, StringComparison.OrdinalIgnoreCase));

    private static Tier Match(ChartMetadata m, string phrase, string[] words)
    {
        bool Title(ReadOnlySpan<char> s) => m.Title.AsSpan().Contains(s, Comparison) ||
            m.TitleUnicode.AsSpan().Contains(s, Comparison);
        bool Artist(ReadOnlySpan<char> s) => m.Artist.AsSpan().Contains(s, Comparison) ||
            m.ArtistUnicode.AsSpan().Contains(s, Comparison);
        bool Chart(ReadOnlySpan<char> s) => m.Creator.AsSpan().Contains(s, Comparison) ||
            m.Difficulty.AsSpan().Contains(s, Comparison);
        bool Credit(ReadOnlySpan<char> s) => Artist(s) || Chart(s);

        if (phrase.Equals(m.Title, Comparison) || phrase.Equals(m.TitleUnicode, Comparison)) return Tier.Title;
        if (m.Title.StartsWith(phrase, Comparison) || m.TitleUnicode?.StartsWith(phrase, Comparison) == true)
            return Tier.Prefix;
        if (Title(phrase)) return Tier.Partial;
        if (Artist(phrase)) return Tier.Artist;
        // Either side can be a multi-word name. Never split inside a quoted term.
        int split = 0;
        for (int i = 0; i < words.Length - 1; i++)
        {
            split += words[i].Length;
            var left = phrase.AsSpan(0, split);
            var right = phrase.AsSpan(split + 1);
            if (Title(left) && Credit(right) || Title(right) && Credit(left)) return Tier.TitleAndCredit;
            split++;
        }
        if (Chart(phrase)) return Tier.Chart;
        if (words.Length > 1)
        {
            foreach (string word in words)
                if (!Title(word) && !Credit(word)) return Tier.Other;
            return Tier.Words;
        }
        return m.Osu?.Source?.Contains(phrase, Comparison) == true ? Tier.Source : Tier.Other;
    }
}
