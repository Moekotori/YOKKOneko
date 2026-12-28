using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// The same width can mean a single DJMAX playfield or a double BMS deck.
internal struct KeyCounts
{
    public int Four, Five, Six, Seven, Eight, Nine, Ten, Double;

    public void Add(ChartMetadata chart)
    {
        switch (chart.Keys)
        {
            case 4: Four++; break;
            case 5: Five++; break;
            case 6: Six++; break;
            case 7: Seven++; break;
            case 8: Eight++; break;
            case 9: Nine++; break;
            case 10 when !chart.Bms().Double: Ten++; break;
            case 10 or 14 when chart.Bms().Double: Double++; break;
        }
    }
}
