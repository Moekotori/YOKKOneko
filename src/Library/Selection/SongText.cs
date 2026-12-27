namespace YokkoNeko.Library.Selection;

// Search and candidate indexing must see exactly the same fields, without an iterator per chart.
internal struct SongText(IndexedChart chart)
{
    public static string Width(int keys) => keys switch
    {
        4 => "4k", 5 => "5k", 6 => "6k", 7 => "7k", 8 => "8k", 9 => "9k", 10 => "10k", 14 => "14k", _ => ""
    };

    private int position = -1;
    public readonly SongText GetEnumerator() => this;
    public bool MoveNext() => ++position < 11;
    public readonly string? Current => position switch
    {
        0 => chart.Metadata.Title, 1 => chart.Metadata.TitleUnicode,
        2 => chart.Metadata.Artist, 3 => chart.Metadata.ArtistUnicode,
        4 => chart.Metadata.Difficulty, 5 => chart.Metadata.Creator,
        6 => chart.Metadata.Osu?.Tags, 7 => chart.Metadata.Osu?.Source,
        8 => chart.FormatName,
        9 => chart.Metadata.HasScratch ? "scratch 转盘" : null,
        _ => chart.Metadata.Bms().Double ? "DP" : null
    };
}
