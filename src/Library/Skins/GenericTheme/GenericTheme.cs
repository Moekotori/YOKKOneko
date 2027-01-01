using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Shimi9999's GenericTheme. Only the CC BY-SA images are embedded (see NOTICE.txt).
// Resolve the fixed atlas once on the loading worker, including both DP decks.
internal static class GenericTheme
{
    public static readonly SkinInfo Info = new(new("10703773-8844-47af-8481-809cc39723cd"),
        "GenericTheme", "Shimi9999 · CC BY-SA 3.0", "BMS", [4, 5, 6, 7, 8, 9, 10, 12, 14, 16]);

    private const float Unit = 480f / 1080;

    public static PreparedSkin Load(BmsLayout layout, BmsHoldMode holds,
        Func<byte[], SkinPixels> decode, CancellationToken token)
    {
        var atlas = new BmsAtlas("GenericTheme", decode, token);
        var flash = atlas.Add(Light(atlas.Read("yellowcross"))) with
        {
            Columns = 4, Rows = 4,
            Animation = new(Enumerable.Range(0, 16).ToArray(),
                Enumerable.Range(1, 16).Select(n => n * .155 / 16).ToArray())
        };
        var notes = atlas.Read("notes");
        var beams = Light(atlas.Read("keybeam"));
        bool hell = holds == BmsHoldMode.HellCharge;
        (SkinLane Lane, Sprite Beam) Column(int x, int width, uint color, uint accent)
        {
            Sprite Note(int y, int height) => atlas.Add(BmsAtlas.Slice(notes, x, y, width, height));
            var active = Note(hell ? 306 : 144, hell ? 36 : 72) with
            {
                Rows = 2, Animation = new([0, 1], [.128, .256])
            };
            var lane = new SkinLane(width * Unit, 3 * Unit, color, Tap: Note(12, 12),
                Head: Note(hell ? 252 : 72, 24), Body: Note(hell ? 288 : 108, hell ? 18 : 36),
                Tail: Note(hell ? 228 : 48, 24), ActiveBody: active,
                Flash: flash, FlashWidth: 255 * Unit, Glow: flash, GlowWidth: 155 * Unit, LightColor: accent);
            return (lane, atlas.Add(BmsAtlas.Slice(beams, x - 108, 0, width, beams.Height)));
        }

        var white = Column(216, 60, 0x08090bff, 0xe6ebf5ff);
        var blue = Column(276, 48, 0x000000ff, 0x467effff);
        var disc = layout.Manual ? Column(108, 108, 0x0e0406ff, 0xff4253ff) : default;
        var lanes = new SkinLane[layout.Lanes];
        var lights = new Sprite[layout.Lanes];
        for (int i = 0; i < lanes.Length; i++)
        {
            int key = (i - layout.FirstKey) % layout.Width;
            (lanes[i], lights[i]) = layout.IsScratch(i) ? disc : (key & 1) == 0 ? white : blue;
            if (layout.Double && i + 1 == lanes.Length / 2) lanes[i] = lanes[i] with { Gap = 16 * Unit };
        }

        var mode = new SkinMode(lanes, HitPosition: 854 * Unit, JudgementLine: false,
            ColumnStart: layout.Double ? null : 54 * Unit, ScorePosition: 285,
            BarHeight: 1.6f, BarColor: 0xffffff48);
        var stage = new GenericArtwork(atlas.Add(atlas.Read("frame_lane")), atlas.Add(Light(atlas.Read("glow"))),
            atlas.Add(atlas.Read("judgeline")), lights, atlas.Add(atlas.Read("separate")), atlas.Add(atlas.Read("SquadaOne")));
        token.ThrowIfCancellationRequested();
        return new(mode, atlas.Images) { Id = Info.Id, Bms = stage };
    }

    // The upstream player blends these sheets additively over black. Convert to
    // straight alpha once so their black matte cannot cover the judgement line.
    private static SkinPixels Light(SkinPixels pixels)
    {
        foreach (var data in pixels.Strips)
        for (int i = 0; i < data.Length; i += 4)
        {
            int a = Math.Max(data[i], Math.Max(data[i + 1], data[i + 2]));
            data[i + 3] = (byte)(data[i + 3] * a / 255);
            if (a is 0 or 255) continue;
            data[i] = (byte)(data[i] * 255 / a);
            data[i + 1] = (byte)(data[i + 1] * 255 / a);
            data[i + 2] = (byte)(data[i + 2] * 255 / a);
        }
        return pixels;
    }
}
