using System.Buffers.Binary;
using System.Text;

namespace YokkoNeko.Import;

// Plain PTFF and RESPECT trailer files place the same instrument and track data
// in different records. Keep byte offsets out of the lane and timing conversion.
internal sealed class DjmaxBinary
{
    internal readonly record struct Sound(int Track, uint Tick, int Id, int Volume, int Duration);
    private static readonly UTF8Encoding Utf8 = new(false, true);
    public readonly Dictionary<int, string> Files = [];
    public readonly List<Sound> Sounds = [];
    public readonly BeatEvents Tempos = new();
    private readonly int resolution;
    public double Beat(long tick) => tick * 4d / resolution;
    public int Active { get; private set; }

    private static InvalidDataException Invalid() => new("issue.chart.djmax");
    private static int U16(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);
    private static uint U32(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    private static float Float(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadSingleLittleEndian(bytes);
    private static ReadOnlySpan<byte> Take(ref ReadOnlySpan<byte> data, int size)
    {
        if ((uint)size > data.Length) throw Invalid();
        var record = data[..size];
        data = data[size..];
        return record;
    }

    public DjmaxBinary(ReadOnlySpan<byte> data, bool respect, CancellationToken token)
    {
        int tracks, instruments;
        float bpm;
        bool extended = false;
        if (respect)
        {
            if (data.Length < 34 || U32(data) != 0) throw Invalid();
            int offset = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
            if (offset < 8 || offset > data.Length - 26) throw Invalid();
            var trailer = data[offset..];
            instruments = U16(trailer);
            tracks = U16(trailer[2..]);
            resolution = U16(trailer[4..]);
            bpm = Float(trailer[6..]);
            data = data[8..offset];
        }
        else
        {
            var header = Take(ref data, 24);
            if (!header.StartsWith("PTFF"u8) || header[4] > 1) throw Invalid();
            extended = header[4] == 1;
            resolution = U16(header[6..]);
            bpm = Float(header[8..]);
            tracks = U16(header[12..]);
            instruments = U16(header[22..]);
        }
        if (tracks is < 4 or > 256 || instruments > 4096 || resolution == 0) throw Invalid();
        Tempos.At(0).Bpm = bpm;
        for (int i = 0; i < instruments; i++)
        {
            token.ThrowIfCancellationRequested();
            var entry = Take(ref data, respect ? 67 : extended ? 68 : 66);
            var name = entry[^64..];
            int end = name.IndexOf((byte)0);
            if (end >= 0) name = name[..end];
            if (name.IsEmpty) continue;
            int id = respect || extended ? U16(entry) : entry[0];
            try { Files[id] = Utf8.GetString(name); }
            catch (DecoderFallbackException) { Files[id] = CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetString(name); }
        }

        int remaining = 250_000;
        int stride = respect ? 13 : extended ? 16 : 11;
        for (int track = 0; track < tracks; track++)
        {
            token.ThrowIfCancellationRequested();
            var header = Take(ref data, respect ? 74 : extended ? 80 : 78);
            if (!respect && !header.StartsWith("EZTR"u8)) throw Invalid();
            uint size = U32(header[(respect ? 70 : 74)..]);
            if (!respect && size % stride != 0) throw Invalid();
            long count = respect ? size : size / stride;
            if (count > remaining || count * stride > data.Length) throw Invalid();
            remaining -= (int)count;
            for (int n = 0; n < count; n++)
            {
                if ((n & 1023) == 0) token.ThrowIfCancellationRequested();
                var row = Take(ref data, stride);
                uint tick = U32(row);
                var payload = row[(extended ? 8 : 5)..];
                if (row[4] == 3)
                    Tempos.At(Beat(tick)).Bpm = Float(payload);
                else if (row[4] == 1)
                {
                    if (track == 0) throw Invalid();
                    int id = respect || extended ? U16(payload) : payload[0];
                    var fields = payload[(respect || extended ? 2 : 1)..];
                    int volume = (Math.Min((int)fields[0], 127) * 100 + 63) / 127;
                    Sounds.Add(new(track, tick, id, volume, U16(fields[3..])));
                    if (track <= 11) Active |= 1 << track;
                }
            }
        }
    }
}
