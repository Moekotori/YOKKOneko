using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Stable identities for selection and per-skin HUD profiles. Only the selected
// theme is decoded, with one shared set of sprites per shape or lane colour.
internal static class NoteThemes
{
    private static readonly SkinInfo Arrow = new(new("73448994-6ab5-4697-bc79-d591bb4f2171"),
        "Lilac Arrow", "", "YOKKO", [4, 7]);
    private static readonly SkinInfo Soda = new(new("a1a6fe1b-b9db-4071-913a-8c12da5cd53d"),
        "Soda Dot", "", "YOKKO", [4, 7]);
    private static readonly SkinInfo Frost = new(new("9626c431-655a-48cc-a86d-45391f3d87c4"),
        "Frost Brick", "", "YOKKO", [4, 7]);
    public static readonly IReadOnlyList<SkinInfo> All = [Frost, Soda, Arrow];

    public static PreparedSkin Load(Guid id, int keys, Func<byte[], SkinPixels> decode, CancellationToken token)
    {
        if (keys is not (4 or 7)) throw new InvalidDataException("issue.skin.layout");
        var atlas = new BmsAtlas("Notes", decode, token);
        bool bars = id == Frost.Id;
        var lanes = id == Arrow.Id ? Arrows(atlas, keys) : Columns(atlas, keys, !bars);
        AddHolds(atlas, lanes, id == Arrow.Id ? HoldEnd.Pointed : bars ? HoldEnd.Flat : HoldEnd.Round);
        // Centre-anchored notes use the visible centre at contact, not the
        // bottom edge specified by an osu!mania HitPosition.
        var mode = new SkinMode(lanes, HitPosition: bars && keys == 7 ? 429 : 426,
            JudgementLine: false, Centered: true, BarHeight: id == Soda.Id ? .6f : 0, BarColor: 0xcbeaff35)
            { SolidLanes = true };
        token.ThrowIfCancellationRequested();
        return new(mode, atlas.Images) { Id = id };
    }

    private static SkinLane[] Arrows(BmsAtlas atlas, int keys)
    {
        var sheet = atlas.Read("arrow");
        float width = keys == 4 ? 69 : 55;
        Sprite Cell(int row) => Slice(atlas, sheet, 160 * row, 160);
        SkinLane Shape(int row) => new(width, 0, 0x000000ff, Tap: Cell(row),
            Key: Cell(row + 1), Pressed: Cell(row + 2), Head: Cell(row + 3));
        static SkinLane Turn(SkinLane lane, float angle) => lane with
        {
            Tap = lane.Tap! with { Rotation = angle }, Head = lane.Head! with { Rotation = angle },
            Key = lane.Key! with { Rotation = angle }, Pressed = lane.Pressed! with { Rotation = angle }
        };

        var up = Shape(0);
        var left = Turn(up, -90);
        var right = Turn(up, 90);
        if (keys == 4)
        {
            var inner = up with { Tap = Cell(4) };
            return [left, inner, Turn(inner, 180), right];
        }
        var diamond = Shape(5);
        var diagonal = Shape(9);
        return [left, diagonal, Turn(up, 180), diamond, up, Turn(diagonal, 90), right];
    }

    private static SkinLane[] Columns(BmsAtlas atlas, int keys, bool soda)
    {
        float width = soda ? (keys == 4 ? 70 : 55) : (keys == 4 ? 66 : 47);
        var palette = new SkinLane[keys == 4 ? 2 : 3];
        for (int i = 0; i < palette.Length; i++)
        {
            var sheet = atlas.Read((soda ? "soda" : "frost") + i);
            int height = soda ? 160 : 56;
            palette[i] = new(width, 0, 0x000000ff,
                Tap: Slice(atlas, sheet, 0, height), Key: Slice(atlas, sheet, height, height),
                Pressed: Slice(atlas, sheet, 2 * height, height));
        }
        if (keys == 7) return [palette[0], palette[1], palette[0], palette[2], palette[0], palette[1], palette[0]];
        float gap = soda ? 2 : 0;
        return [palette[0] with { Gap = gap }, palette[1] with { Gap = gap },
            palette[1] with { Gap = gap }, palette[0]];
    }

    // The centre strip stretches to the release position in either direction.
    private static void AddHolds(BmsAtlas atlas, SkinLane[] lanes, HoldEnd shape)
    {
        int halfWidth = shape switch
        {
            HoldEnd.Pointed => 58,
            HoldEnd.Flat => lanes.Length == 4 ? 67 : 72,
            _ => lanes.Length == 4 ? 60 : 64
        };
        var idle = HoldPixels.End(shape, halfWidth, false);
        var held = HoldPixels.End(shape, halfWidth, true);
        var tail = atlas.Add(idle);
        var heldTail = atlas.Add(held);
        var body = Slice(atlas, idle, idle.Height / 2, 1);
        var heldBody = Slice(atlas, held, held.Height / 2, 1);
        for (int i = 0; i < lanes.Length; i++)
            lanes[i] = lanes[i] with { Tail = tail, ActiveTail = heldTail, Body = body, ActiveBody = heldBody };
    }

    private static Sprite Slice(BmsAtlas atlas, SkinPixels sheet, int y, int height) =>
        atlas.Add(BmsAtlas.Slice(sheet, 0, y, 160, height));
}
