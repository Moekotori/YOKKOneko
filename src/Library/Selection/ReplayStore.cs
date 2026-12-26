using System.Security.Cryptography;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Binary edges preserve fractional input times. Only the local profile chooses the directory.
// Persist the trace before linking a score. A failed trace write must never lose the score.
public sealed class ReplayStore(string profile)
{
    private const int Signature = 0x01524e59; // YNR, version 1
    private const int Wide = 0x02524e59; // YNR2: four lane bits and a full re-grip mask + 1
    private const int EdgeSize = 10, WideEdgeSize = 13;
    private const int Limit = 2_000_000;
    private const int MaxHeader = 65536;
    private readonly string directory = Path.Combine(profile, "replays");
    private sealed record Header(string Chart, ChartFormat Format, int Keys, int Offset,
        JudgementProfile Profile, ManiaModConfigurationEnvelope Configuration);

    public string Save(string identity, ChartFormat format, int keys, int offset,
        JudgementProfile judgement, ManiaModSet mods, ReadOnlySpan<PlayInput> inputs)
    {
        if (inputs.Length > Limit || keys is < 1 or > PlayChart.MaxLanes)
            throw new InvalidDataException("回放超出容量");
        var header = JsonSerializer.SerializeToUtf8Bytes(new Header(identity, format, keys, offset,
            judgement, ManiaModConfigurationCodec.Capture(mods)));
        if (header.Length > MaxHeader) throw new InvalidDataException("回放配置过大");
        Directory.CreateDirectory(directory);
        string id = Guid.NewGuid().ToString("N"), path = Path.Combine(directory, id + ".ynr");
        string temporary = path + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using var writer = new BinaryWriter(output);
                bool wide = keys > 7;
                int flag = wide ? 16 : 8;
                writer.Write(wide ? Wide : Signature);
                writer.Write(header.Length);
                writer.Write(header);
                writer.Write(inputs.Length);
                foreach (ref readonly var input in inputs)
                {
                    writer.Write(input.TimeMs);
                    if ((uint)input.Lane >= keys || (uint)input.RegripCode > 1 << keys)
                        throw new InvalidDataException("回放按键无效");
                    writer.Write((byte)(input.Lane | (input.Down ? flag : 0)));
                    if (wide) writer.Write(input.RegripCode);
                    else writer.Write((byte)input.RegripCode);
                }
                writer.Flush();
                output.Position = 0;
                writer.Write(SHA256.HashData(output));
                writer.Flush();
                output.Flush(true);
            }
            File.Move(temporary, path);
            return id;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public (PlayReplay Replay, int Offset) Open(string id, string identity, ChartFormat format, int keys,
        int? autoScratchKeys = null)
    {
        if (!Guid.TryParseExact(id, "N", out var key)) throw new InvalidDataException("回放编号无效");
        using var source = File.OpenRead(Path.Combine(directory, key.ToString("N") + ".ynr"));
        if (source.Length is < 44 or > 44 + MaxHeader + WideEdgeSize * Limit)
            throw new InvalidDataException("回放长度错误");
        var data = new byte[source.Length - 32];
        source.ReadExactly(data);
        Span<byte> digest = stackalloc byte[32];
        source.ReadExactly(digest);
        if (!SHA256.HashData(data).AsSpan().SequenceEqual(digest)) throw new InvalidDataException("回放校验失败");
        using var input = new MemoryStream(data, writable: false);
        using var reader = new BinaryReader(input);
        bool wide = reader.ReadInt32() switch
        {
            Signature => false, Wide => true, _ => throw new InvalidDataException("不支持的回放版本")
        };
        int size = reader.ReadInt32();
        if (size is <= 0 or > MaxHeader || size > data.Length - 12) throw new InvalidDataException("回放配置无效");
        var header = JsonSerializer.Deserialize<Header>(reader.ReadBytes(size));
        if (header?.Chart != identity || header.Format != format ||
            header.Keys != keys && (format != ChartFormat.Bms || header.Keys != autoScratchKeys) ||
            (header.Keys > 7) != wide ||
            header.Offset is < -3000 or > 3000 || header.Profile == null || header.Configuration == null)
            throw new InvalidDataException("回放与谱面或配置不匹配");
        int count = reader.ReadInt32();
        if (count is < 0 or > Limit || input.Length - input.Position != count * (wide ? WideEdgeSize : EdgeSize))
            throw new InvalidDataException("回放输入数量无效");
        var inputs = new PlayInput[count];
        for (int i = 0; i < count; i++)
        {
            double at = reader.ReadDouble();
            byte packed = reader.ReadByte();
            int flag = wide ? 16 : 8;
            if (packed >= 2 * flag) throw new InvalidDataException("回放按键无效");
            inputs[i] = new(at, packed & (flag - 1), (packed & flag) != 0)
                { RegripCode = wide ? reader.ReadInt32() : reader.ReadByte() };
        }
        return (new(format, identity, "", header.Keys, header.Profile, ManiaModConfigurationCodec.Restore(header.Configuration),
            inputs, local: true), header.Offset);
    }
}
