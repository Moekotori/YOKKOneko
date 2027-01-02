using System.Security.Cryptography;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using static YokkoNeko.Import.Replays.NekoReplay;

namespace YokkoNeko.Library.Selection;

// Binary edges preserve fractional input times. Only the local profile chooses the directory.
// Persist the trace before linking a score. A failed trace write must never lose the score.
public sealed class ReplayStore(string profile)
{
    private readonly string directory = Path.Combine(profile, "replays");

    public string Save(string identity, ChartFormat format, int keys, int offset,
        JudgementProfile judgement, ManiaModSet mods, ReadOnlySpan<PlayInput> inputs,
        ReplaySummary? summary = null, long playedAt = 0, double? stoppedAtMs = null)
    {
        Directory.CreateDirectory(directory);
        string id = Guid.NewGuid().ToString("N"), path = Path.Combine(directory, id + ".ynr");
        string temporary = path + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                Write(output, identity, format, keys, offset, judgement, mods, inputs, summary, playedAt, stoppedAtMs);
                output.Flush(true);
            }
            File.Move(temporary, path);
            return id;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static void Write(Stream output, string identity, ChartFormat format, int keys, int offset,
        JudgementProfile judgement, ManiaModSet mods, ReadOnlySpan<PlayInput> inputs,
        ReplaySummary? summary, long playedAt, double? stoppedAtMs)
    {
        if (inputs.Length > Limit || keys is < 1 or > PlayChart.MaxLanes)
            throw new InvalidDataException("issue.replay.capacity");
        var header = JsonSerializer.SerializeToUtf8Bytes(new Header(identity, format, keys, offset,
            judgement, ManiaModConfigurationCodec.Capture(mods), summary?.Bounded(), playedAt, stoppedAtMs));
        if (header.Length > MaxHeader) throw new InvalidDataException("issue.replay.settings_size");
        using var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = VersionFor(keys);
        bool wide = version != Signature;
        int flag = DownFlag(version);
        writer.Write(version);
        writer.Write(header.Length);
        writer.Write(header);
        writer.Write(inputs.Length);
        foreach (ref readonly var input in inputs)
        {
            writer.Write(input.TimeMs);
            if ((uint)input.Lane >= keys || (uint)input.RegripCode > 1 << keys)
                throw new InvalidDataException("issue.replay.input");
            writer.Write((byte)(input.Lane | (input.Down ? flag : 0)));
            if (wide) writer.Write(input.RegripCode);
            else writer.Write((byte)input.RegripCode);
        }
        writer.Flush();
        output.Position = 0;
        writer.Write(SHA256.HashData(output));
        writer.Flush();
    }

    public string Export(string id, string destination, string format = "", IndexedChart? chart = null)
    {
        if (!Guid.TryParseExact(id, "N", out var key)) throw new InvalidDataException("issue.replay.id");
        var source = Path.Combine(directory, key.ToString("N") + ".ynr");
        return new Replays.ArchiveTransfer(Path.GetDirectoryName(directory)!).Export(source, destination, format, chart);
    }

    public (PlayReplay Replay, int Offset) Open(string id, string identity, ChartFormat format, int keys,
        int? autoScratchKeys = null)
    {
        if (!Guid.TryParseExact(id, "N", out var key)) throw new InvalidDataException("issue.replay.id");
        using var source = File.OpenRead(Path.Combine(directory, key.ToString("N") + ".ynr"));
        var replay = Read(source);
        if (replay.ChartKey != identity || replay.Format != format ||
            replay.Keys != keys && (format != ChartFormat.Bms || replay.Keys != autoScratchKeys))
            throw new InvalidDataException("issue.replay.mismatch");
        return (replay, replay.RecordedOffsetMs!.Value);
    }
}
