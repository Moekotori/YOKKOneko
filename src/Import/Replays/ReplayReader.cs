using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using SharpCompress.Compressors.LZMA;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import.Replays;

public static class ReplayReader
{
    public const int MaxEvents = 1_000_000;
    public const int MaxBytes = 32 * 1024 * 1024;

    public static bool Supports(string path) => Path.GetExtension(path).ToLowerInvariant() is
        ".osr" or ".mr" or ".qr" or ".ettr" or ".gz" or ".brd" or ".ynr" or ".ykr" ||
        EtternaReplay.IsScoreName(Path.GetFileName(path));

    // A mixed stable Data/r folder can contain thousands of other game modes.
    // Reject them before allocating a buffer or hashing the complete recording.
    public static byte[] ReadContent(Stream stream, string name)
    {
        long size = stream.Length;
        if (size is <= 0 or > MaxBytes) throw new InvalidDataException("issue.replay.oversized");
        if (name.EndsWith(".osr", StringComparison.OrdinalIgnoreCase))
        {
            OsuReplay.RequireMania(stream.ReadByte());
            stream.Position = 0;
        }
        var data = new byte[size];
        stream.ReadExactly(data);
        if (stream.Length != size) throw new IOException("issue.replay.busy");
        return data;
    }

    public static ReplayRecording Decode(Stream stream, string path, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (stream.Length - stream.Position is <= 0 or > MaxBytes || !Supports(path))
            throw new InvalidDataException("issue.replay.format");
        using var reader = new BinaryReader(stream, Encoding.UTF8, true);
        try
        {
            return Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".osr" => OsuReplay.Read(reader, token),
                ".mr" => MalodyReplay.Read(reader, token),
                ".qr" => QuaverReplay.Read(reader, token),
                ".ynr" => NekoReplay.Decode(stream, token),
                ".brd" => BeatorajaReplay.Read(stream, token),
                ".ykr" => YokkoReplay.Read(stream, token),
                _ => EtternaReplay.Read(stream, token)
            };
        }
        catch (Exception ex) when (ex is IOException or FormatException or OverflowException or ArgumentException
            or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException
            or NotSupportedException or SharpCompress.Common.SharpCompressException)
        {
            throw new InvalidDataException("issue.replay.corrupt", ex);
        }
    }

    // Upgrade existing summaries without decompressing frames or reinterpreting lazer mods.
    public static double ReadArchivedAccuracy(Stream stream, ReplayHeader header)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, true);
        if (header.Source == ReplaySource.Quaver)
            return QuaverReplay.ReadPrefix(reader).Summary.Accuracy ?? -1;
        if (header.Source != ReplaySource.Osu) return -1;
        var hits = OsuReplay.ReadPrefix(reader).Hits;
        if (hits.Judged == 0) return -1;
        var style = header.Rules == JudgementProfile.Preset(JudgeStyle.OsuStable).Label()
            ? JudgeStyle.OsuStable : JudgeStyle.OsuLazer;
        return (hits with { Style = style }).Accuracy;
    }

    public static PlayReplay Read(Stream stream, string path, CancellationToken token = default)
    {
        return Decode(stream, path, token).Original ??
            throw new InvalidDataException("issue.replay.match");
    }

    internal static string Text(BinaryReader reader, bool fixedLength = false)
    {
        int size = fixedLength ? reader.ReadInt32() : reader.Read7BitEncodedInt();
        if (size is < 0 or > 1048576) throw new InvalidDataException("issue.replay.string");
        var bytes = reader.ReadBytes(size);
        if (bytes.Length != size) throw new EndOfStreamException("issue.replay.corrupt");
        return Encoding.UTF8.GetString(bytes);
    }

    internal static string Md5(string hash) => hash.Length == 32 && hash.All(char.IsAsciiHexDigit)
        ? hash : throw new InvalidDataException("issue.replay.identity");

    internal static double Number(ReadOnlySpan<char> value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n))
            return n;
        throw new InvalidDataException("issue.replay.number");
    }

    internal static ManiaModSet WithRate(List<ManiaModId> mods, double rate, int? seed = null)
    {
        if (rate != 1) mods.Add(rate < 1 ? ManiaModId.HalfTime : ManiaModId.DoubleTime);
        return new(mods, randomSeed: seed, fixedRateSpeedChange: rate);
    }

    internal static string Lzma(BinaryReader reader, int size, CancellationToken token, int limit = MaxBytes)
    {
        if (size < 13 || size > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("issue.replay.compressed");
        var properties = reader.ReadBytes(5);
        long expanded = reader.ReadInt64();
        if (expanded < -1 || expanded > limit || properties[0] >= 225 ||
            BitConverter.ToUInt32(properties, 1) > 32 * 1024 * 1024)
            throw new InvalidDataException("issue.replay.parameters");
        // Keep the decoder away from lazer's score metadata after the frame block.
        using var compressed = new MemoryStream(reader.ReadBytes(size - 13), false);
        using var data = LzmaStream.Create(properties, compressed, compressed.Length, expanded);
        return Expand(data, token, limit, expanded);
    }

    internal static string Expand(Stream data, CancellationToken token, int limit = MaxBytes, long expected = -1)
    {
        using var output = new MemoryStream();
        byte[] buffer = new byte[16384];
        int count;
        while ((count = data.Read(buffer)) > 0)
        {
            token.ThrowIfCancellationRequested();
            if (output.Length + count > limit) throw new InvalidDataException("issue.replay.expanded");
            output.Write(buffer, 0, count);
        }
        if (expected >= 0 && output.Length != expected) throw new EndOfStreamException("issue.replay.corrupt");
        return Encoding.UTF8.GetString(output.GetBuffer(), 0, (int)output.Length);
    }

    // osu! stores delta times and two dummy cursor frames. Quaver stores absolute song time.
    internal static PlayReplay Frames(string data, bool osu, string hash, string player, int? keys,
        JudgementProfile profile, ManiaModSet mods, CancellationToken token, long playedAt,
        ReadOnlySpan<int> laneMap = default, Result? recorded = null, bool keepSamples = false)
    {
        var events = new List<PlayInput>();
        List<int>? samples = keepSamples ? [] : null;
        int maxMask = (1 << (osu ? ChartMetadata.MaxManiaKeys : 7)) - 1;
        int pressed = 0;
        double last = double.NegativeInfinity;
        void Change(double at, int mask)
        {
            if (at < last && osu) return;
            if (at < last || mask < 0 || mask > maxMask) throw new InvalidDataException("issue.replay.frame");
            if (samples != null && at != last)
            {
                if (samples.Count == MaxEvents) throw new InvalidDataException("issue.replay.samples");
                samples.Add(checked((int)at));
            }
            last = at;
            int changed = pressed ^ mask;
            for (int i = 0; changed != 0; i++, changed >>= 1)
                if ((changed & 1) != 0) events.Add(new(at, i, (mask & (1 << i)) != 0));
            if (events.Count > MaxEvents) throw new InvalidDataException("issue.replay.events");
            pressed = mask;
        }

        var remaining = data.AsSpan();
        double time = 0;
        int frames = 0;
        var intro = new (double Time, int Mask)[3];
        void FlushIntro()
        {
            if (frames >= 2 && intro[1].Time < intro[0].Time)
            {
                intro[1].Time = intro[0].Time;
                intro[0].Time = 0;
            }
            if (frames == 3 && intro[0].Time > intro[2].Time)
                intro[0].Time = intro[1].Time = intro[2].Time;
            for (int i = 0; i < frames; i++)
                if (intro[i].Mask >= 0) Change(intro[i].Time, intro[i].Mask);
        }
        Span<Range> fields = stackalloc Range[5];
        while (!remaining.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            int end = remaining.IndexOf(',');
            var frame = (end < 0 ? remaining : remaining[..end]).Trim();
            remaining = end < 0 ? [] : remaining[(end + 1)..];
            if (frame.IsEmpty) continue;
            int count = frame.Split(fields, '|');
            if (count != (osu ? 4 : 2)) throw new InvalidDataException("issue.replay.frame_format");
            if (osu && frame[fields[0]].SequenceEqual("-12345")) continue;
            double stamp = Number(frame[fields[0]]);
            time = osu ? time + Math.Round(stamp) : stamp;
            double state = Number(frame[fields[1]]);
            if (state < 0 || state != Math.Truncate(state) || state > maxMask)
                throw new InvalidDataException("issue.replay.unsupported");
            int mask = (int)state;
            if (osu && frames < 3)
            {
                bool dummy = frames < 2 && mask == 256 && Number(frame[fields[2]]) == -500;
                intro[frames++] = (time, dummy ? -1 : mask);
                if (frames == 3) FlushIntro();
            }
            else Change(time, mask);
        }
        if (frames < 3) FlushIntro();
        // Quaver always records the absolute song clock, even when it loaded
        // an osu! or Etterna map with a different native replay time origin.
        return new(osu ? ChartFormat.OsuMania : ChartFormat.Quaver, hash, player, keys,
            profile, mods, CollectionsMarshal.AsSpan(events), laneMap: laneMap, sampleTimes: CollectionsMarshal.AsSpan(samples))
            { PlayedAt = playedAt, UsesChartTime = !osu, RecordedResult = recorded };
    }
}
