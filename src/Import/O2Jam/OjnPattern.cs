using YokkoNeko.Core.Play;
using static System.Buffers.Binary.BinaryPrimitives;

namespace YokkoNeko.Import;

internal static class OjnPattern
{
    private readonly record struct Row(int Measure, double Position, int Channel, int Value)
    {
        public int Type => (Value >> 24) & 3;
        public int Volume => ((Value >> 20) & 15) is > 0 and var v ? (v * 100 + 8) / 16 : 100;
        public string Sample => OjmBank.Name((Value & 0xffff) - 1, (Value & (4 << 24)) != 0);
    }

    public static (NoteSummary Notes, double Bpm) Read(ReadOnlySpan<byte> bytes, int count, double bpm,
        ChartBody? body, CancellationToken token, Action<string>? warning)
    {
        if (count is <= 0 or > 250_000) throw OjnReader.Invalid();
        var rows = new List<Row>();
        var fractions = new Dictionary<int, double>();
        int last = 0;
        for (int p = 0; p < count; p++)
        {
            token.ThrowIfCancellationRequested();
            if (bytes.Length < 8) throw OjnReader.Invalid();
            int measure = ReadInt32LittleEndian(bytes), channel = ReadUInt16LittleEndian(bytes[4..]);
            int slots = ReadUInt16LittleEndian(bytes[6..]);
            bytes = bytes[8..];
            if (measure is < 0 or >= 250_000 || slots * 4 > bytes.Length) throw OjnReader.Invalid();
            last = Math.Max(last, measure);
            for (int i = 0; i < slots; i++, bytes = bytes[4..])
            {
                int value = ReadInt32LittleEndian(bytes);
                if (value == 0 || channel >= 2 && (value & 0xffff) == 0) continue;
                if (channel == 0)
                {
                    double length = BitConverter.Int32BitsToSingle(value) * 4d;
                    if (!double.IsFinite(length) || length is < (1d / 48) or > 1024) throw OjnReader.Invalid();
                    fractions[measure] = length;
                    continue;
                }
                if (rows.Count >= 500_000) throw OjnReader.Invalid();
                rows.Add(new(measure, (double)i / slots, channel, value));
            }
        }

        // Packages may be ordered by channel. Resolve measure lengths and tempo
        // before pairing holds, including tails in another measure or tempo.
        var bars = new double[last + 2];
        for (int m = 0; m <= last; m++) bars[m + 1] = bars[m] + fractions.GetValueOrDefault(m, 4);
        double Beat(Row row) => bars[row.Measure] + row.Position * (bars[row.Measure + 1] - bars[row.Measure]);
        var changes = new BeatEvents();
        changes.At(0).Bpm = bpm;
        foreach (var row in rows)
            if (row.Channel == 1) changes.At(Beat(row)).Bpm = BitConverter.Int32BitsToSingle(row.Value);
        var clock = changes.Build(token);
        var notes = new NoteSummary(body, 7);
        var holds = new Row?[7];
        bool repaired = false;
        double lastBeat = 0;
        foreach (var row in rows.OrderBy(r => r.Measure).ThenBy(r => r.Position))
        {
            token.ThrowIfCancellationRequested();
            if (row.Channel == 1) continue;
            double beat = Beat(row);
            int lane = row.Channel - 2;
            if (lane >= 7)
            {
                if (row.Type != 3) body?.Cue(clock.Time(beat), row.Sample, row.Volume);
                continue;
            }
            // Only consecutive head/tail pairs on one lane are unambiguous.
            // Preserve orphaned events as taps without inventing a release time.
            if (holds[lane] is Row start)
            {
                holds[lane] = null;
                if (row.Type == 3 && Beat(start) < beat)
                {
                    Add(start, beat);
                    continue;
                }
                repaired = true;
                Add(start, Beat(start));
            }
            if (row.Type == 2) holds[lane] = row;
            else
            {
                repaired |= row.Type == 3;
                Add(row, beat);
            }
        }
        foreach (var pending in holds)
            if (pending is Row start)
            {
                repaired = true;
                Add(start, Beat(start));
            }
        if (repaired) warning?.Invoke("issue.chart.ojn_orphan");
        if (body != null)
            body.Timing = clock.Timing(0, lastBeat, explicitBars: bars.TakeWhile(b => b <= lastBeat).Select(clock.Time).ToArray());
        return (notes, clock.InitialBpm);

        void Add(Row head, double end)
        {
            double from = Beat(head);
            notes.Add(head.Channel - 2, clock.Time(from), clock.Time(end), NoteSummary.Color(from),
                new HitSample { Layer = body?.Layer(head.Sample, head.Volume) ?? 0 });
            lastBeat = Math.Max(lastBeat, end);
        }
    }
}
