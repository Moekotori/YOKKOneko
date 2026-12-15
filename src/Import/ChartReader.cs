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
        extension.Equals(".bml", StringComparison.OrdinalIgnoreCase);

    public static PlayChart ReadMania(ReadOnlySpan<byte> bytes, CancellationToken token = default)
    {
        var objects = new List<Note>();
        var timing = new List<TimingChange>();
        var data = Read(bytes, ".osu", token, objects, timing);
        if (data?.Keys is not (4 or 7)) throw new InvalidDataException("仅支持 4K / 7K osu!mania");
        return new PlayChart(data.Keys.Value, objects, new ChartTiming(timing), data.Osu!.DrainRate, data.Osu.OverallDifficulty);
    }

    public static ChartMetadata? Read(ReadOnlySpan<byte> bytes, string extension, CancellationToken token = default)
        => Read(bytes, extension, token, null);

    private static ChartMetadata? Read(ReadOnlySpan<byte> bytes, string extension, CancellationToken token, List<Note>? objects, List<TimingChange>? timing = null)
    {
        token.ThrowIfCancellationRequested();
        if (extension.Equals(".osu", StringComparison.OrdinalIgnoreCase))
        {
            var buffer = ArrayPool<char>.Shared.Rent(bytes.Length);
            try
            {
                int length = Utf8.GetChars(bytes, buffer);
                return OsuReader.Read(buffer.AsSpan(0, length).TrimStart('\uFEFF'), token, objects, timing);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }
        }
        if (!IsBms(extension)) throw new InvalidDataException("Unsupported chart extension.");
        string text;
        try
        {
            text = Utf8.GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            text = CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetString(bytes);
        }

        return BmsReader.Read(text, extension.Equals(".bme", StringComparison.OrdinalIgnoreCase), token);
    }

    internal static double Number(ReadOnlySpan<char> value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n)
            ? n : throw new InvalidDataException("Invalid chart number.");
}
