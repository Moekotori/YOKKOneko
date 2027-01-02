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
        extension.Equals(".pms", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bmson", StringComparison.OrdinalIgnoreCase);

    public static bool IsSimfile(ReadOnlySpan<char> extension) =>
        extension.Equals(".sm", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".ssc", StringComparison.OrdinalIgnoreCase);

    public static bool IsOjn(ReadOnlySpan<char> extension) => extension.Equals(".ojn", StringComparison.OrdinalIgnoreCase);

    public static ReadOnlySpan<byte> OjnCover(ReadOnlySpan<byte> data) => OjnReader.Cover(data);

    private static bool IsDjmax(ReadOnlySpan<char> extension) =>
        extension.Equals(".pt", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bytes", StringComparison.OrdinalIgnoreCase);

    public static bool IsPlayableFormat(ReadOnlySpan<char> extension) =>
        extension.Equals(".osu", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mc", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".qua", StringComparison.OrdinalIgnoreCase) || IsSimfile(extension) || IsBms(extension) || IsDjmax(extension) || IsOjn(extension);

    public static PlayChart ReadMania(ReadOnlySpan<byte> bytes, CancellationToken token = default)
        => ReadPlayable(bytes, ".osu", 0, token);

    public static (bool Storyboard, bool Video) InspectOsuVisuals(ReadOnlySpan<byte> bytes, ReadOnlyMemory<byte> shared,
        string? audio, Func<string, bool> hasVideo, CancellationToken token)
    {
        var buffer = ArrayPool<char>.Shared.Rent(bytes.Length);
        try { return OsuStoryboard.Inspect(OsuText(bytes, buffer), shared, audio, hasVideo, token); }
        finally { ArrayPool<char>.Shared.Return(buffer); }
    }

    // A multi-chart file may begin with empty or unsupported blocks. Match Read().
    public static PlayChart ReadPlayable(ReadOnlySpan<byte> bytes, string extension, CancellationToken token = default)
        => ReadPlayable(bytes, extension, IsSimfile(extension) || IsOjn(extension) ? Read(bytes, extension, token)?.DifficultyIndex ?? 0 : 0, token);

    public static PlayChart ReadPlayable(ReadOnlySpan<byte> bytes, string extension,
        int difficultyIndex, CancellationToken token = default, ReadOnlyMemory<byte> sharedStoryboard = default,
        bool readStoryboard = true, bool autoScratch = false, Func<string, string?>? resolveBga = null,
        string? fileName = null, bool? readVideo = null, bool analysisOnly = false, int expectedNotes = 0)
    {
        if (!IsPlayableFormat(extension)) throw new InvalidDataException("issue.chart.format");
        var body = new ChartBody { AnalysisOnly = analysisOnly, ReadStoryboard = readStoryboard, ReadVideo = readVideo ?? readStoryboard,
            ResolveBga = resolveBga, SharedStoryboard = sharedStoryboard,
            SampleLimit = IsBms(extension) || IsDjmax(extension) || IsOjn(extension) ? 4096 : 512, AutoScratch = autoScratch };
        // Index counts are hints, never a substitute for parsing and validating the file.
        if (analysisOnly) body.Notes.EnsureCapacity(Math.Clamp(expectedNotes, 0, 32_768));
        var data = Parse(bytes, extension, token, body, difficultyIndex, null, fileName).FirstOrDefault();
        // OsuReader checks the mania layout when building the note body.
        if (data == null || data.Format is not (ChartFormat.Bms or ChartFormat.Djmax or
            ChartFormat.OsuMania or ChartFormat.Etterna) &&
            (data.PlayKeys is not (4 or 7) || data.HasScratch))
            throw new InvalidDataException("issue.chart.keys");
        var bms = data.Bms(autoScratch);
        if (body.ReadVideo && BackgroundMovie(data) is { } movie)
            body.Storyboard = new(true, [], [], -1, 0, [new(movie, 0)]);
        var samples = body.Samples();
        if (data.Format == ChartFormat.OsuMania && samples.Cues.Length != 0)
            samples = samples with { HasStoryboardCues = true };
        return new PlayChart(bms == default ? data.PlayKeys : bms.Lanes, body.Notes, body.Timing,
            data.Osu?.DrainRate ?? 5, data.Osu?.OverallDifficulty ?? 5, samples,
            allowStacks: data.Format is ChartFormat.OsuMania or ChartFormat.Bms or ChartFormat.Quaver or ChartFormat.Djmax, bms: bms,
            minimumEndMs: bms.Automatic ? (int)data.EndTimeMs!.Value : 0)
            { Storyboard = body.Storyboard, AudioLeadInMs = body.AudioLeadInMs, ReplayOffsetMs = body.ReplayOffsetMs,
                HoldMode = body.HoldMode, Breaks = body.Breaks?.ToArray() ?? [] };
    }

    // A direct video reference in a single-background format starts with the audio clock.
    public static string? BackgroundMovie(ChartMetadata data) =>
        data.Format is ChartFormat.Quaver or ChartFormat.Malody or ChartFormat.Etterna &&
        data.BackgroundName is { } name && BgaMedia.IsVideo(name) ? name : null;

    public static ChartMetadata? Read(ReadOnlySpan<byte> bytes, string extension, CancellationToken token = default)
        => ReadAll(bytes, extension, token).FirstOrDefault();

    public static IReadOnlyList<ChartMetadata> ReadAll(ReadOnlySpan<byte> bytes, string extension,
        CancellationToken token = default, Action<string>? warning = null, string? fileName = null)
        => Parse(bytes, extension, token, null, null, warning, fileName);

    private static IReadOnlyList<ChartMetadata> Parse(ReadOnlySpan<byte> bytes, string extension,
        CancellationToken token, ChartBody? body, int? selected, Action<string>? warning, string? fileName)
    {
        token.ThrowIfCancellationRequested();
        if (IsOjn(extension)) return OjnReader.Read(bytes, selected, body, fileName, token, warning);
        if (IsSimfile(extension)) return SimfileReader.Read(LegacyText(bytes), selected, body, token, warning,
            extension.Equals(".ssc", StringComparison.OrdinalIgnoreCase));
        if (selected is not (null or 0)) throw new InvalidDataException("issue.chart.difficulty");
        ChartMetadata? metadata;
        if (extension.Equals(".osu", StringComparison.OrdinalIgnoreCase))
        {
            var buffer = ArrayPool<char>.Shared.Rent(bytes.Length);
            try { metadata = OsuReader.Read(OsuText(bytes, buffer), token, body); }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }
        }
        else if (extension.Equals(".mc", StringComparison.OrdinalIgnoreCase))
            metadata = MalodyReader.Read(bytes, body, token);
        else if (extension.Equals(".qua", StringComparison.OrdinalIgnoreCase))
            metadata = QuaverReader.Read(Utf8.GetString(bytes).TrimStart('\uFEFF'), body, token);
        else if (IsDjmax(extension))
            metadata = DjmaxReader.Read(bytes, extension.Equals(".bytes", StringComparison.OrdinalIgnoreCase), fileName, body, token);
        else if (extension.Equals(".bmson", StringComparison.OrdinalIgnoreCase))
            metadata = BmsonReader.Read(bytes, body, token);
        else if (IsBms(extension))
            metadata = BmsReader.Read(LegacyText(bytes), extension, body, token);
        else throw new InvalidDataException("issue.chart.extension");
        if (body == null && metadata?.Format is ChartFormat.Malody or ChartFormat.Quaver)
            metadata = metadata with { ReplayKey = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)) };
        if (body == null && metadata?.Format == ChartFormat.Bms)
            metadata = metadata with { BmsMd5 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)) };
        return metadata == null ? [] : [metadata];
    }

    private static ReadOnlySpan<char> OsuText(ReadOnlySpan<byte> bytes, char[] buffer)
    {
        int length;
        try { length = Utf8.GetChars(bytes, buffer); }
        catch (DecoderFallbackException)
        {
            length = CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetChars(bytes, buffer);
        }
        return buffer.AsSpan(0, length).TrimStart('\uFEFF');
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
            ? n : throw new InvalidDataException("issue.chart.number");

    // Malformed optional gauge and difficulty headers must not prevent opening a playable chart.
    internal static double? BmsPositive(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) &&
        double.IsFinite(n) && n > 0 ? n : null;
}
