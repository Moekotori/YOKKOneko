using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

// Legacy YOKKO stores judged times, with transitions in v1/2 and a key mask in v3.
// The old gameplay-model fingerprint is not the digest of the source file.
internal static class YokkoReplay
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, MaxDepth = 16
    };

    private sealed record Document(int SchemaVersion, string Ruleset, string BeatmapFingerprint, string? SourceHash,
        int KeyCount, DateTimeOffset RecordedAt, string? JudgementMode, int? EtternaJustice,
        ManiaModConfigurationEnvelope ModConfiguration, JsonElement Inputs, JsonElement Frames, string? ReplayChecksum);

    public static ReplayRecording Read(Stream stream, CancellationToken token)
    {
        var data = JsonSerializer.Deserialize<Document>(stream, Json);
        if (data is not { SchemaVersion: >= 1 and <= 3, Ruleset: "mania", KeyCount: 4 or 7,
                BeatmapFingerprint.Length: 64, ModConfiguration: not null } ||
            !data.BeatmapFingerprint.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("issue.legacy.keys");
        if (data.SourceHash is not { Length: 32 or 64 } hash || !hash.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("issue.legacy.chart");
        var profile = (data.SchemaVersion == 1 ? "Yokko" : data.JudgementMode) switch
        {
            "Yokko" => JudgementProfile.Default,
            "Etterna" when data.EtternaJustice is >= 4 and <= 9 => new(JudgeStyle.Etterna, data.EtternaJustice.Value),
            "Quaver" => JudgementProfile.Preset(JudgeStyle.Quaver),
            "OsuStable" => JudgementProfile.Preset(JudgeStyle.OsuStable),
            "BmsBeatoraja" => JudgementProfile.Preset(JudgeStyle.Bms7),
            _ => throw new InvalidDataException("issue.legacy.judgement")
        };
        var mods = ManiaModConfigurationCodec.Restore(data.ModConfiguration);
        if (mods.IsAutomation || mods.KeyConversionTarget != null || mods.HasDualStages)
            throw new InvalidDataException("issue.legacy.convert");
        bool masks = data.SchemaVersion == 3;
        var list = masks ? data.Frames : data.Inputs;
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is <= 0 or > MaxEvents)
            throw new InvalidDataException("issue.legacy.frames");
        var events = new List<PlayInput>(list.GetArrayLength());
        using var checksum = new MemoryStream();
        using var writer = new BinaryWriter(checksum, Encoding.UTF8, true);
        if (masks)
        {
            writer.Write("yokko-replay-v3");
            writer.Write(data.BeatmapFingerprint);
            writer.Write(hash);
            writer.Write(data.KeyCount);
            writer.Write(data.RecordedAt.UtcTicks);
            writer.Write(data.JudgementMode ?? "");
            writer.Write(data.EtternaJustice ?? int.MinValue);
            writer.Write(JsonSerializer.Serialize(data.ModConfiguration, Json));
            writer.Write(list.GetArrayLength());
        }
        int previous = 0;
        double time = double.NegativeInfinity;
        foreach (var frame in list.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            double at = frame.GetProperty("timeMilliseconds").GetDouble();
            if (!double.IsFinite(at) || at < time || at is < -60000 or > 86460000)
                throw new InvalidDataException("issue.legacy.time");
            time = at;
            if (masks)
            {
                int mask = frame.GetProperty("pressedLanes").GetInt32();
                if ((uint)mask >= 1 << data.KeyCount) throw new InvalidDataException("issue.legacy.mask");
                writer.Write(at);
                writer.Write((ulong)mask);
                for (int lane = 0; lane < data.KeyCount; lane++)
                    if (((previous ^ mask) & (1 << lane)) != 0)
                        events.Add(new(at, lane, (mask & (1 << lane)) != 0));
                previous = mask;
            }
            else
            {
                int lane = frame.GetProperty("lane").GetInt32();
                if ((uint)lane >= data.KeyCount) throw new InvalidDataException("issue.legacy.lane");
                events.Add(new(at, lane, frame.GetProperty("isPressed").GetBoolean()));
            }
            if (events.Count > MaxEvents) throw new InvalidDataException("issue.legacy.events");
        }
        if (events.Count == 0) throw new InvalidDataException("issue.legacy.empty");
        if (masks && (data.ReplayChecksum is not { Length: 64 } digest ||
            !SHA256.HashData(checksum.GetBuffer().AsSpan(0, (int)checksum.Length)).AsSpan()
                .SequenceEqual(Convert.FromHexString(digest))))
            throw new InvalidDataException("issue.legacy.verify");
        var header = new ReplayHeader(ReplaySource.Yokko, hash, null, data.KeyCount, data.KeyCount, "",
            profile.Label(), string.Join(" ", mods.DisplayLabels), events.Count, data.RecordedAt.ToUnixTimeSeconds());
        return new(header, chart => new(chart.Format, hash, "", header.Keys, profile, mods,
            CollectionsMarshal.AsSpan(events), local: true) { PlayedAt = header.PlayedAt });
    }
}
