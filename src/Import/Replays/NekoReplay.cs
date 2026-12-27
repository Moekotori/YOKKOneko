using System.Security.Cryptography;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import.Replays;

public static class NekoReplay
{
    public const int Signature = 0x01524e59; // YNR, version 1
    public const int Wide = 0x02524e59; // YNR2: four lane bits and a full re-grip mask + 1
    public const int EdgeSize = 10, WideEdgeSize = 13;
    public const int Limit = 2_000_000;
    public const int MaxHeader = 65536;
    public sealed record Header(string Chart, ChartFormat Format, int Keys, int Offset,
        JudgementProfile Profile, ManiaModConfigurationEnvelope Configuration,
        ReplaySummary? Summary = null, long PlayedAt = 0);

    public static PlayReplay Read(Stream source, CancellationToken token = default) => Decode(source, token).Original!;

    internal static ReplayRecording Decode(Stream source, CancellationToken token)
    {
        if (source.Length is < 44 or > 44 + MaxHeader + WideEdgeSize * Limit)
            throw new InvalidDataException("issue.neko.length");
        var data = new byte[source.Length - 32];
        source.ReadExactly(data);
        Span<byte> digest = stackalloc byte[32];
        source.ReadExactly(digest);
        if (!SHA256.HashData(data).AsSpan().SequenceEqual(digest)) throw new InvalidDataException("issue.neko.verify");
        using var input = new MemoryStream(data, writable: false);
        using var reader = new BinaryReader(input);
        bool wide = reader.ReadInt32() switch
        {
            Signature => false, Wide => true, _ => throw new InvalidDataException("issue.neko.version")
        };
        int size = reader.ReadInt32();
        if (size is <= 0 or > MaxHeader || size > data.Length - 12) throw new InvalidDataException("issue.neko.settings");
        var header = JsonSerializer.Deserialize<Header>(reader.ReadBytes(size));
        if (header?.Chart is not { Length: > 0 and <= 80 } || !Enum.IsDefined(header.Format) ||
            header.Keys is < 1 or > PlayChart.MaxLanes || (header.Keys > 7) != wide ||
            header.Offset is < -3000 or > 3000 || header.Profile == null || header.Configuration == null)
            throw new InvalidDataException("issue.replay.mismatch");
        int count = reader.ReadInt32();
        if (count is < 0 or > Limit || input.Length - input.Position != count * (wide ? WideEdgeSize : EdgeSize))
            throw new InvalidDataException("issue.neko.count");
        var inputs = new PlayInput[count];
        for (int i = 0; i < count; i++)
        {
            if ((i & 4095) == 0) token.ThrowIfCancellationRequested();
            double at = reader.ReadDouble();
            byte packed = reader.ReadByte();
            int flag = wide ? 16 : 8;
            if (packed >= 2 * flag) throw new InvalidDataException("issue.replay.input");
            inputs[i] = new(at, packed & (flag - 1), (packed & flag) != 0)
                { RegripCode = wide ? reader.ReadInt32() : reader.ReadByte() };
        }
        var replay = new PlayReplay(header.Format, header.Chart, "", header.Keys, header.Profile,
            ManiaModConfigurationCodec.Restore(header.Configuration), inputs, local: true)
            { RecordedOffsetMs = header.Offset, PlayedAt = header.PlayedAt };
        return ReplayRecording.Direct(ReplaySource.Neko, replay, header.Summary);
    }
}
