using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Original YOKKO deck. All widths refer to a 1080-high monitor, then convert
// once to the same projection and touch geometry as any other play skin.
internal static class Orbit
{
    public static readonly SkinInfo Info = new(new("92fbc2c1-f4a7-4fb1-b6b6-c8a1ed828d53"),
        "ORBIT", "YOKKO Neko", "BMS", [4, 5, 6, 7, 8, 9, 10, 12, 14, 16]);
    private const float Unit = 480f / 1080;

    public static PreparedSkin Load(BmsLayout layout, BmsHoldMode holds,
        Func<byte[], SkinPixels> decode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var atlas = new BmsAtlas("Orbit", decode, token);
        bool dp = layout.Double;
        (SkinLane Lane, Sprite Beam, Sprite Key) Column(int width, uint background, uint light, bool raised = false)
        {
            var tap = atlas.Add(OrbitPixels.Note(width, light, false));
            var cap = atlas.Add(OrbitPixels.Note(width, light, true));
            var tail = holds == BmsHoldMode.Normal ? cap : atlas.Add(OrbitPixels.Note(width, 0xffc259ff, true));
            var body = atlas.Add(OrbitPixels.Ribbon(light, false));
            var active = atlas.Add(OrbitPixels.Ribbon(holds == BmsHoldMode.HellCharge ? 0xffad3aff : light, true));
            var lane = new SkinLane(width * Unit, (dp ? 2 : 3) * Unit, background, Tap: tap,
                Head: cap, Body: body, Tail: tail, ActiveBody: active with { Rows = 16, Fps = 32 }, LightColor: light);
            return (lane, atlas.Add(OrbitPixels.Beam(light)), atlas.Add(OrbitPixels.Keycap(raised)));
        }

        var ivory = Column(dp ? 54 : 79, 0x111923ff, 0xe0f4ffff);
        var blue = Column(dp ? 43 : 59, 0x060c16ff, 0x358affff, true);
        var disc = layout.Manual ? Column(dp ? 100 : 122, 0x1b1019ff, 0xff365aff) : default;
        var lanes = new SkinLane[layout.Lanes];
        var beams = new Sprite[lanes.Length];
        var caps = new Sprite[lanes.Length];
        for (int i = 0; i < lanes.Length; ++i)
        {
            int key = (i - layout.FirstKey) % layout.Width;
            (lanes[i], beams[i], caps[i]) = layout.IsScratch(i) ? disc : (key & 1) == 0 ? ivory : blue;
            if (dp && i + 1 == lanes.Length / 2) lanes[i] = lanes[i] with { Gap = 24 * Unit };
        }
        var mode = new SkinMode(lanes, HitPosition: 901 * Unit, JudgementLine: false,
            ColumnStart: (dp ? 46 : 64) * Unit, ScorePosition: 280, BarHeight: 1.5f, BarColor: 0xb2cee960);
        var artwork = new OrbitArtwork(layout, beams, caps, atlas.Add(OrbitPixels.Disc()), atlas.Add(OrbitPixels.Flare()));
        token.ThrowIfCancellationRequested();
        return new(mode, atlas.Images) { Id = Info.Id, Bms = artwork };
    }
}
