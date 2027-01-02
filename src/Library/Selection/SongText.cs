namespace YokkoNeko.Library.Selection;

// Search and candidate indexing must see exactly the same fields, without an iterator per chart.
internal struct SongText(IndexedChart chart)
{
    private static readonly string[] widths = Enumerable.Range(0, Core.ChartMetadata.MaxManiaKeys + 1)
        .Select(k => k == 0 ? "" : $"{k}k").ToArray();
    public static string Width(int keys) => (uint)keys < widths.Length ? widths[keys] : "";

    private int position = -1;
    public readonly SongText GetEnumerator() => this;
    public bool MoveNext() => ++position < 11;
    public readonly string? Current => position switch
    {
        0 => chart.Metadata.Title, 1 => chart.Metadata.TitleUnicode,
        2 => chart.Metadata.Artist, 3 => chart.Metadata.ArtistUnicode,
        4 => chart.Metadata.Difficulty, 5 => chart.Metadata.Creator,
        6 => chart.Metadata.Osu?.Tags, 7 => chart.Metadata.Osu?.Source,
        8 when chart.Metadata.Format == Core.ChartFormat.O2Jam => "O2Jam 劲乐团 오투잼",
        8 => chart.Metadata.Format == Core.ChartFormat.Etterna ? "Etterna StepMania" : chart.FormatName,
        9 => chart.Metadata.HasScratch ? "scratch 转盘" : null,
        _ => chart.Metadata.Bms().Double ? "DP" : null
    };
}
