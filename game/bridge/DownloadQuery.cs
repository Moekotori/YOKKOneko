using Godot;
using Godot.Collections;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

// Also available in the standalone scene without creating the network or library adapters.
public partial class DownloadQuery : RefCounted
{
    private static ChartFormat Format(bool bms) => bms ? ChartFormat.Bms : ChartFormat.OsuMania;

    public Dictionary Read(bool bms, string text)
    {
        var query = ChartQuery.Parse(Format(bms), text);
        return new()
        {
            ["word"] = query.Text, ["keys"] = query.Keys, ["minimum"] = query.Minimum ?? -1,
            ["maximum"] = query.Maximum ?? -1, ["problem"] = query.Problem, ["filtered"] = query.Filtered
        };
    }

    public string Compose(bool bms, string word, int keys, double minimum, double maximum) =>
        new ChartQuery(Format(bms), word, keys, minimum < 0 ? null : minimum, maximum < 0 ? null : maximum).Compose();

    public double BandEnd(bool bms, int number) => ChartQuery.BandEnd(Format(bms), number);

    public bool Matches(bool bms, string text, int keys, double rating) =>
        ChartQuery.Parse(Format(bms), text).Matches(keys, rating);
}
