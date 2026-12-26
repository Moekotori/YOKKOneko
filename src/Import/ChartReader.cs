using System.Buffers;
using System.Globalization;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

public static class ChartReader
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static bool IsBms(ReadOnlySpan<char> extension) =>
        extension.Equals(".bms", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bme", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bml", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bmson", StringComparison.OrdinalIgnoreCase);

    public static bool IsSimfile(ReadOnlySpan<char> extension) =>
        extension.Equals(".sm", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".ssc", StringComparison.OrdinalIgnoreCase);

    public static bool IsPlayableFormat(ReadOnlySpan<char> extension) =>
        extension.Equals(".osu", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mc", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".qua", StringComparison.OrdinalIgnoreCase) || IsSimfile(extension) || IsBms(extension);

    public static PlayChart ReadMania(ReadOnlySpan<byte> bytes, CancellationToken token = default)
        => ReadPlayable(bytes, ".osu", 0, token);

    // Simfiles may begin with unsupported step types. Use the same default as Read().
    public static PlayChart ReadPlayable(ReadOnlySpan<byte> bytes, string extension, CancellationToken token = default)
        => ReadPlayable(bytes, extension, IsSimfile(extension) ? Read(bytes, extension, token)?.DifficultyIndex ?? 0 : 0, token);

    public static PlayChart ReadPlayable(ReadOnlySpan<byte> bytes, string extension,
        int difficultyIndex, CancellationToken token = default, ReadOnlyMemory<byte> sharedStoryboard = default,
        bool readStoryboard = true, bool autoScratch = false)
    {
        if (!IsPlayableFormat(extension)) throw new InvalidDataException("不支持此谱面格式");
        var body = new ChartBody { ReadStoryboard = readStoryboard, SharedStoryboard = sharedStoryboard,
            SampleLimit = IsBms(extension) ? 4096 : 512, AutoScratch = autoScratch };
        var data = Parse(bytes, extension, token, body, difficultyIndex, null).FirstOrDefault();
        if (data == null || data.Format != ChartFormat.Bms && (data.PlayKeys is not (4 or 7) || data.HasScratch))
            throw new InvalidDataException("请选择 4K 或 7K 键盘谱面");
        var bms = data.Bms(autoScratch);
        var samples = body.Samples();
        if (data.Format == ChartFormat.OsuMania && samples.Cues.Length != 0)
            samples = samples with { HasStoryboardCues = true };
        return new PlayChart(bms == default ? data.PlayKeys : bms.Lanes, body.Notes, body.Timing,
            data.Osu?.DrainRate ?? 5, data.Osu?.OverallDifficulty ?? 5, samples,
            allowStacks: data.Format is ChartFormat.OsuMania or ChartFormat.Bms, bms: bms,
            minimumEndMs: bms.Automatic ? (int)data.EndTimeMs!.Value : 0)
            { Storyboard = body.Storyboard, AudioLeadInMs = body.AudioLeadInMs, ReplayOffsetMs = body.ReplayOffsetMs,
                HoldMode = body.HoldMode };
    }

    public static ChartMetadata? Read(ReadOnlySpan<byte> bytes, string extension, CancellationToken token = default)
        => ReadAll(bytes, extension, token).FirstOrDefault();

    public static IReadOnlyList<ChartMetadata> ReadAll(ReadOnlySpan<byte> bytes, string extension,
        CancellationToken token = default, Action<string>? warning = null)
        => Parse(bytes, extension, token, null, null, warning);

    private static IReadOnlyList<ChartMetadata> Parse(ReadOnlySpan<byte> bytes, string extension,
        CancellationToken token, ChartBody? body, int? selected, Action<string>? warning)
    {
        token.ThrowIfCancellationRequested();
        if (IsSimfile(extension)) return SimfileReader.Read(LegacyText(bytes), selected, body, token, warning);
        if (selected is not (null or 0)) throw new InvalidDataException("谱面难度不存在");
        ChartMetadata? metadata;
        if (extension.Equals(".osu", StringComparison.OrdinalIgnoreCase))
        {
            var buffer = ArrayPool<char>.Shared.Rent(bytes.Length);
            try
            {
                int length;
                try { length = Utf8.GetChars(bytes, buffer); }
                catch (DecoderFallbackException)
                {
                    length = CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetChars(bytes, buffer);
                }
                metadata = OsuReader.Read(buffer.AsSpan(0, length).TrimStart('\uFEFF'), token, body);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }
        }
        else if (extension.Equals(".mc", StringComparison.OrdinalIgnoreCase))
            metadata = MalodyReader.Read(bytes, body, token);
        else if (extension.Equals(".qua", StringComparison.OrdinalIgnoreCase))
            metadata = QuaverReader.Read(Utf8.GetString(bytes).TrimStart('\uFEFF'), body, token);
        else if (extension.Equals(".bmson", StringComparison.OrdinalIgnoreCase))
            metadata = BmsonReader.Read(bytes, body, token);
        else if (IsBms(extension))
            metadata = BmsReader.Read(LegacyText(bytes), extension.Equals(".bme", StringComparison.OrdinalIgnoreCase), body, token);
        else throw new InvalidDataException("Unsupported chart extension.");
        if (body == null && metadata?.Format is ChartFormat.Malody or ChartFormat.Quaver)
            metadata = metadata with { ReplayKey = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)) };
        return metadata == null ? [] : [metadata];
    }

    internal static string LegacyText(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return Utf8.GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetString(bytes);
        }
    }

    internal static double Number(ReadOnlySpan<char> value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n)
            ? n : throw new InvalidDataException("Invalid chart number.");
}
