using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Compile only the parts used by this particular layout. Art is cropped on
// the loading worker and shared by all lanes that refer to the same tile.
internal sealed class ImportedDeck(Dictionary<int, SkinPixels> sheets, Dictionary<int, SkinPixels> output)
{
    private readonly Dictionary<BmsTile, Sprite> sprites = [];
    private long remaining = 16L << 20;

    private Sprite Tile(BmsTile part)
    {
        if (sprites.TryGetValue(part, out var cached)) return cached;
        if (!sheets.TryGetValue(part.Image, out var sheet)) throw new InvalidDataException("issue.skin.atlas");
        var (x, y, w, h) = part.Region;
        if (w <= 0) w = sheet.Width - x;
        if (h <= 0) h = sheet.Height - y;
        if (part.Columns < 1 || part.Rows < 1 || w < part.Columns || h < part.Rows || x < 0 || y < 0 ||
            w > sheet.Width - x || h > sheet.Height - y) throw new InvalidDataException("issue.skin.atlas");
        int columns = part.CycleMs > 0 ? part.Columns : 1, rows = part.CycleMs > 0 ? part.Rows : 1;
        w = w / part.Columns * columns;
        h = h / part.Rows * rows;
        if (w > 8192 || h > 8192 || (remaining -= (long)w * h) < 0)
            throw new InvalidDataException("issue.skin.textures");
        int index = output.Count;
        output.Add(index, BmsAtlas.Slice(sheet, x, y, w, h));
        return sprites[part] = new([index], part.CycleMs > 0 ? 1000f * columns * rows / part.CycleMs : 0, columns, rows);
    }

    private SkinLane ApplyParts(SkinLane lane, Dictionary<BmsPart, BmsTile> parts, bool hell)
    {
        Sprite? Find(BmsPart regular, BmsPart? charge = null)
        {
            if (hell && charge.HasValue && parts.TryGetValue(charge.Value, out var tile)) return Tile(tile);
            return parts.TryGetValue(regular, out var image) ? Tile(image) : null;
        }
        var tap = Find(BmsPart.Tap);
        var body = Find(BmsPart.Body, BmsPart.HellBody);
        return lane with
        {
            Tap = tap ?? lane.Tap,
            Head = Find(BmsPart.Head, BmsPart.HellHead) ?? tap ?? lane.Head,
            Tail = Find(BmsPart.End, BmsPart.HellEnd) ?? tap ?? lane.Tail,
            Body = body ?? lane.Body,
            ActiveBody = Find(BmsPart.Active, BmsPart.HellActive) ?? body ?? lane.ActiveBody,
            Special = Find(BmsPart.Mine) is { } mine ? new(mine) : lane.Special
        };
    }

    public static PreparedSkin Apply(Guid id, BmsSkinDesign design, PreparedSkin parent,
        Dictionary<int, SkinPixels> sheets, BmsHoldMode holds, CancellationToken token)
    {
        var stage = (OrbitArtwork)parent.Bms!;
        var layout = stage.Layout;
        var lanes = parent.Mode.Lanes;
        var atlas = new ImportedDeck(sheets, parent.Images);
        var hit = parent.Mode.HitPosition;
        float? start = null;
        int mapped = 0;
        for (int i = 0; i < lanes.Length; ++i)
        {
            token.ThrowIfCancellationRequested();
            int key = i - layout.FirstKey;
            if (!layout.IsScratch(i) && (key < 0 || key >= layout.Keys)) continue;
            int control = layout.IsScratch(i) ? (i == 0 ? 0 : 10) : key / layout.Width * 10 + key % layout.Width + 1;
            var column = design.Lanes.FirstOrDefault(l => l.Control == control);
            if (column == null) continue;
            lanes[i] = atlas.ApplyParts(lanes[i], column.Parts, holds == BmsHoldMode.HellCharge);
            if (column.Parts.ContainsKey(BmsPart.Tap)) ++mapped;
            if (column.Position is not { } p) continue;
            float scale = 480f / design.Height;
            if (start == null)
            {
                start = Math.Clamp(p.X * scale, 10, design.Width * scale);
                hit = Math.Clamp(p.Y * scale, 320, 435);
            }
            float width = Math.Clamp(p.Width * scale, lanes[i].Width * .6f, lanes[i].Width * 1.65f);
            lanes[i] = lanes[i] with { Width = width };
        }
        if (mapped == 0) throw new InvalidDataException("issue.skin.notes");
        var mode = parent.Mode with { HitPosition = hit, ColumnStart = start ?? parent.Mode.ColumnStart };
        BmsMonitor? monitor = design.Screen is { Width: > 0, Height: > 0 } b
            ? new((float)b.X / design.Width, (float)b.Y / design.Height,
                (float)b.Width / design.Width, (float)b.Height / design.Height) : null;
        return parent with { Id = id, Mode = mode, Bms = stage with { Screen = monitor } };
    }
}
