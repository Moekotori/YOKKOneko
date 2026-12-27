namespace YokkoNeko.Core.Skins;

// References are indices into the installed package, never external paths.
// Controls use 0 for scratch, 1..9 for keys, and +10 for player two.
public sealed record BmsSkinDesign(int Keys, int Width, int Height, BmsSkinLane[] Lanes, BmsBox? Screen)
{
    public IEnumerable<int> Images() => Lanes.SelectMany(lane => lane.Parts.Values).Select(part => part.Image).Distinct();
}

public sealed record BmsSkinLane(int Control, BmsBox? Position, Dictionary<BmsPart, BmsTile> Parts);
public enum BmsPart { Tap, Head, End, Body, Active, HellHead, HellEnd, HellBody, HellActive, Mine }
public readonly record struct BmsBox(int X, int Y, int Width, int Height);
public readonly record struct BmsTile(int Image, BmsBox Region, int Columns, int Rows, int CycleMs);
