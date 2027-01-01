using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

internal static class Aerial
{
    public static readonly SkinInfo Info = new(new("a4ef7fd9-f330-4785-9389-3a08d01eb1d1"),
        "aerial", "McEndu · GPL-3.0-or-later", "BMS", [4, 5, 6, 7, 8, 9, 10, 12, 14, 16]);
    private const float Unit = 480f / 1080;

    public static PreparedSkin Load(BmsLayout layout, BmsHoldMode holds,
        Func<byte[], SkinPixels> decode, CancellationToken token)
    {
        var atlas = new BmsAtlas("Aerial", decode, token);
        var notes = atlas.Read("note");
        var lights = atlas.Read("light");
        bool dp = layout.Double;
        (SkinLane, Sprite) Column(int x, int lightX, int source, int width, uint fill, uint accent)
        {
            // Match the visible height across the three keyboard widths.
            int height = (int)Math.Round(17d * source / width);
            Sprite Cap(int y) => atlas.Add(AerialPixels.Cap(BmsAtlas.Slice(notes, x, y, source, height),
                y == 72 && holds != BmsHoldMode.Normal, x == 0));
            Sprite Ribbon(bool active)
            {
                var pixels = BmsAtlas.Slice(notes, x, active ? 160 : 128, source, active ? 96 : 32);
                var body = atlas.Add(AerialPixels.Ribbon(pixels, active, holds == BmsHoldMode.HellCharge));
                return active ? body with { Rows = 96, Fps = 120 } : body;
            }
            var lane = new SkinLane(width * Unit, (dp ? 2 : 3) * Unit, fill,
                Tap: Cap(8), Head: Cap(40), Tail: Cap(72), Body: Ribbon(false), ActiveBody: Ribbon(true),
                LightColor: accent);
            return (lane, atlas.Add(BmsAtlas.Slice(lights, lightX, 162, source, 350)));
        }

        var ivory = Column(256, 120, 60, dp ? 60 : 72, 0x2b294b9c, 0xfff5fbff);
        var rose = Column(384, 200, 40, dp ? 48 : 56, 0x14152eae, 0xffa7d5ff);
        var disc = layout.Manual ? Column(0, 0, 100, dp ? 100 : 112, 0x4b203ea0, 0xff66a9ff) : default;
        var lanes = new SkinLane[layout.Lanes];
        var beams = new Sprite[lanes.Length];
        for (int i = 0; i < lanes.Length; i++)
        {
            int key = (i - layout.FirstKey) % layout.Width;
            (lanes[i], beams[i]) = layout.IsScratch(i) ? disc : (key & 1) == 0 ? ivory : rose;
            if (dp && i + 1 == lanes.Length / 2) lanes[i] = lanes[i] with { Gap = 18 * Unit };
        }
        var mode = new SkinMode(lanes, HitPosition: 890 * Unit, JudgementLine: false,
            ScorePosition: 277, BarHeight: 1.25f, BarColor: 0xffdef536);
        var art = new AerialArtwork(beams, atlas.Add(AerialPixels.Halo()), atlas.Add(AerialPixels.Star()),
            atlas.Add(AerialPixels.Fade()));
        token.ThrowIfCancellationRequested();
        return new(mode, atlas.Images) { Id = Info.Id, Bms = art };
    }
}
