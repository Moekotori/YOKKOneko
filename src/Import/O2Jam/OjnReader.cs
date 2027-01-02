using System.Text;
using YokkoNeko.Core;
using static System.Buffers.Binary.BinaryPrimitives;

namespace YokkoNeko.Import;

// Offsets in the 300-byte PC OJN header are absolute. Keep the original EX/NX/HX
// indices even when a chart has only one playable block.
internal static class OjnReader
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] Names = ["EX", "NX", "HX"];

    public static IReadOnlyList<ChartMetadata> Read(ReadOnlySpan<byte> data, int? selected,
        ChartBody? body, string? fileName, CancellationToken token, Action<string>? warning)
    {
        if (!Header(data) || selected is < 0 or > 2) throw Invalid();
        string stem = Path.GetFileNameWithoutExtension(fileName) ?? "O2Jam";
        string title = Field(data.Slice(108, 64), stem);
        string artist = Field(data.Slice(172, 32), "Unknown");
        string creator = Field(data.Slice(204, 32), "");
        string bank = Field(data.Slice(236, 32), stem + ".ojm");
        float bpm = ReadSingleLittleEndian(data[16..]);
        bool cover = !Cover(data).IsEmpty;
        List<ChartMetadata> result = [];
        for (int i = 0; i < 3; i++)
        {
            if (selected.HasValue && selected != i) continue;
            int count = ReadInt32LittleEndian(data[(64 + i * 4)..]);
            if (count == 0) continue;
            int start = Offset(data, i), end = Offset(data, i + 1);
            for (int j = i + 2; end == 0 && j <= 3; j++) end = Offset(data, j);
            if (end == 0) end = data.Length;
            try
            {
                if (start < 300 || end <= start || end > data.Length) throw Invalid();
                var (notes, initial) = OjnPattern.Read(data[start..end], count, bpm, body, token, warning);
                if (notes.Count == 0) continue;
                int level = ReadUInt16LittleEndian(data[(20 + i * 2)..]);
                result.Add(new(ChartFormat.O2Jam, title, artist, creator, $"{Names[i]} Lv.{level}", 7,
                    notes.Count, notes.Holds, initial, notes.End, bank, cover ? Path.GetFileName(fileName) : null,
                    PlayLevel: level.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    PlayableLengthMs: notes.Length, DifficultyIndex: i));
            }
            catch (InvalidDataException e) when (selected == null)
            {
                warning?.Invoke(e.Message);
            }
        }
        if (result.Count == 0) throw Invalid();
        return result;
    }

    private static int Offset(ReadOnlySpan<byte> data, int index) => ReadInt32LittleEndian(data[(284 + 4 * index)..]);
    private static bool Header(ReadOnlySpan<byte> data) => data.Length >= 300 && data.Slice(4, 4).SequenceEqual("ojn\0"u8);
    internal static InvalidDataException Invalid() => new("issue.chart.ojn");

    public static ReadOnlySpan<byte> Cover(ReadOnlySpan<byte> data)
    {
        if (!Header(data)) return [];
        int offset = Offset(data, 3), length = ReadInt32LittleEndian(data[268..]);
        return offset >= 300 && length > 0 && length <= data.Length - offset ? data.Slice(offset, length) : [];
    }

    private static string Field(ReadOnlySpan<byte> bytes, string fallback)
    {
        int zero = bytes.IndexOf((byte)0);
        if (zero >= 0) bytes = bytes[..zero];
        string text;
        try { text = Utf8.GetString(bytes); }
        catch (DecoderFallbackException) { text = CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetString(bytes); }
        return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
    }
}
