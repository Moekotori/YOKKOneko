using System.Text;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

internal static class StableReader
{
    private static string Text(BinaryReader input) => CollectionIndex.ReadString(input, 1 << 20);

    public static (string Md5, string Folder, string File, StableRow Row)? ReadEntry(BinaryReader input, int version)
    {
        // https://github.com/ppy/osu/wiki/Legacy-database-file-structure
        if (version < 20191106) input.ReadInt32();
        string artist = Text(input), unicodeArtist = Text(input), title = Text(input), unicodeTitle = Text(input);
        string creator = Text(input), difficulty = Text(input), audio = Text(input);
        string md5 = CollectionIndex.ReadString(input, 64);
        string filename = Text(input);
        byte status = input.ReadByte();
        int circles = input.ReadUInt16(), sliders = input.ReadUInt16(), spinners = input.ReadUInt16();
        long ticks = input.ReadInt64();
        float Difficulty() => version < 20140609 ? input.ReadByte() : input.ReadSingle();
        float ar = Difficulty(), cs = Difficulty(), hp = Difficulty(), od = Difficulty();
        input.ReadDouble(); // slider multiplier
        Span<double> stars = stackalloc double[4];
        stars.Fill(-1);
        if (version >= 20140609)
        {
            for (int ruleset = 0; ruleset < 4; ruleset++)
            {
                int pairs = Count(input, 65536);
                for (int j = 0; j < pairs; j++)
                {
                    if (input.ReadByte() != 8) throw new InvalidDataException("Invalid osu! mod pair.");
                    int mods = input.ReadInt32();
                    double rating = input.ReadByte() switch
                    {
                        12 => input.ReadSingle(),
                        13 => input.ReadDouble(),
                        _ => throw new InvalidDataException("Invalid osu! star rating.")
                    };
                    if (mods == 0 && double.IsFinite(rating)) stars[ruleset] = rating;
                }
            }
        }
        int drain = input.ReadInt32(), total = input.ReadInt32();
        int preview = input.ReadInt32();
        int points = Count(input, 1_000_000);
        double? bpm = null;
        for (int i = 0; i < points; i++)
        {
            double beatLength = input.ReadDouble();
            input.ReadDouble();
            if (input.ReadBoolean() && beatLength > 0 && double.IsFinite(60000 / beatLength))
            {
                bpm = 60000 / beatLength;
                Skip(input, (points - i - 1) * 17);
                break;
            }
        }
        int id = input.ReadInt32(), setId = input.ReadInt32();
        input.ReadInt32(); // thread ID
        uint grades = input.ReadUInt32();
        short local = input.ReadInt16();
        input.ReadSingle(); // stack leniency
        int mode = input.ReadByte();
        if (mode > 3) throw new InvalidDataException("Invalid osu! ruleset.");
        string source = Text(input), tags = Text(input);
        short online = input.ReadInt16();
        SkipString(input); // title font
        bool unplayed = input.ReadBoolean();
        long played = input.ReadInt64();
        input.ReadBoolean(); // osz2
        string folder = Text(input);
        Skip(input, version < 20140609 ? 19 : 17);
        byte scroll = input.ReadByte();
        if (md5.Length != 32 || !md5.All(char.IsAsciiHexDigit)) return null;
        var stable = new StableBeatmap(status, id, setId, local, online, drain, total, unplayed, played,
            (byte)(grades >> (8 * mode)), scroll, stars[mode] >= 0 ? stars[mode] : null);
        ChartFormat format = mode switch
        {
            0 => ChartFormat.OsuStandard, 1 => ChartFormat.OsuTaiko, 2 => ChartFormat.OsuCatch, _ => ChartFormat.OsuMania
        };
        int? keys = mode == 3 ? (int)Math.Round(cs) : null;
        if (keys is < 1 or > 20) return null;
        var metadata = new ChartMetadata(format, title, artist, creator, difficulty, keys,
            circles + sliders + spinners, mode == 3 ? sliders : 0, bpm, null, audio, null,
            preview < 0 ? null : preview, TitleUnicode: unicodeTitle, ArtistUnicode: unicodeArtist,
            BeatmapId: id > 0 ? id : null, BeatmapSetId: setId > 0 ? setId : null,
            Osu: new(source, tags, cs, od, ar, hp, stable.NoModStars, stable));
        return (md5, folder, filename, new(ticks, md5, metadata));
    }

    internal static int Count(BinaryReader input, int limit)
    {
        int count = input.ReadInt32();
        return count >= 0 && count <= limit ? count : throw new InvalidDataException("Invalid osu!.db count.");
    }

    internal static void SkipString(BinaryReader input)
    {
        byte tag = input.ReadByte();
        if (tag == 0) return;
        if (tag != 11) throw new InvalidDataException("Invalid osu!.db string.");
        int size = input.Read7BitEncodedInt();
        if (size is < 0 or > 16 * 1024 * 1024) throw new InvalidDataException("Invalid osu!.db field size.");
        Skip(input, size);
    }

    internal static void Skip(BinaryReader input, int count)
    {
        Span<byte> scratch = stackalloc byte[512];
        while (count > 0)
        {
            int size = Math.Min(count, scratch.Length);
            input.BaseStream.ReadExactly(scratch[..size]);
            count -= size;
        }
    }
}
