using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Both formats describe one play layout. Retain references to the used source
// sheets only, so a skin can be reopened without its original folder or ZIP.
internal sealed class BmsSkinPlan(SkinSource source, string entry)
{
    private readonly Dictionary<int, BmsSkinLane> lanes = [];
    public BmsSkinFiles Files { get; } = new(source);
    public int Type { get; set; } = -1;
    public string Name { get; set; } = "";
    public string Author { get; set; } = "";
    public int Width { get; set; } = 640;
    public int Height { get; set; } = 480;
    public BmsBox? Screen { get; set; }
    public static int Keys(int type) => type switch { 0 => 7, 1 => 5, 2 => 14, 3 => 10, 4 => 9, _ => 0 };

    private BmsSkinLane Lane(int number)
    {
        if (!lanes.TryGetValue(number, out var lane)) lanes[number] = lane = new(number, null, []);
        return lane;
    }

    public void Position(int number, BmsBox box)
    {
        if (number is < 0 or > 19 || box.Width < 1 || box.Height < 1) return;
        var lane = Lane(number);
        if (lane.Position == null) lanes[number] = lane with { Position = box };
    }

    public void Add(int number, BmsPart part, string? path, BmsBox region, int columns, int rows, int cycle)
    {
        if (number is < 0 or > 19 || path == null || region.X < 0 || region.Y < 0 ||
            region.Width < -1 || region.Height < -1 || columns is < 0 or > 256 || rows is < 0 or > 256 ||
            columns * rows > 1024) return;
        if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".bmp" or ".jpg" or ".jpeg" or ".webp")) return;
        var parts = Lane(number).Parts;
        if (parts.ContainsKey(part)) return;
        parts.Add(part, new(source.IndexedAsset(path), region, Math.Max(1, columns), Math.Max(1, rows), Math.Max(0, cycle)));
    }

    public SkinDefinition Finish(string format)
    {
        int keys = Keys(Type), width = keys is 10 or 14 ? keys / 2 : keys;
        var used = lanes.Values.Where(l => (l.Control < 10 || keys is 10 or 14) &&
            (l.Control != 0 || keys != 9) && l.Control % 10 <= width && l.Parts.Count != 0)
            .OrderBy(l => l.Control).ToArray();
        if (keys == 0 || !used.Any(l => l.Parts.ContainsKey(BmsPart.Tap)) ||
            Width is < 160 or > 8192 || Height is < 120 or > 8192)
            throw new InvalidDataException("issue.skin.notes");
        string name = string.IsNullOrWhiteSpace(Name) ? Path.GetFileNameWithoutExtension(entry) : Name.Trim();
        return new(name[..Math.Min(name.Length, 128)], Author[..Math.Min(Author.Length, 128)], format, [])
        {
            Deck = new(keys, Width, Height, used, Screen)
        };
    }
}
