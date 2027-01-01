using System.Runtime.InteropServices;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Audio.Decoding;

// A seekable backing track for the normal transport. Worker thread only.
// Decode each referenced file once, scattering blocks to the requested sample positions.
public static class BmsMix
{
    private const int Rate = SampleRanges.Rate;
    private const int Block = 32768; // interleaved stereo samples
    private const int Limit = Rate * 2 * 600;

    public static void Render(PlayChart chart, string[] paths, Stream wave, bool preview, CancellationToken token)
    {
        var requests = new Dictionary<string, List<(int At, float Gain, AudioSliceRequest Range)>>(StringComparer.OrdinalIgnoreCase);
        var samples = chart.Samples;
        var scheduled = new bool[samples.Slices.Length + 1];
        void Schedule(double ms, int layer)
        {
            while (layer > 0)
            {
                var sample = samples.Layers[layer - 1];
                layer = sample.Next;
                string path = paths[sample.File];
                if (path.Length == 0 || scheduled[sample.Slice]) continue;
                AudioSliceRequest range = new(path, 0, double.PositiveInfinity);
                if (sample.Slice > 0)
                {
                    scheduled[sample.Slice] = true;
                    var slice = samples.Slices[sample.Slice - 1];
                    range = new(path, slice.StartMs, slice.EndMs);
                }
                if (!requests.TryGetValue(path, out var starts)) requests.Add(path, starts = []);
                starts.Add((Position(ms), sample.Volume / 100f, range));
            }
        }

        foreach (var cue in samples.Cues) Schedule(cue.At, cue.Layer);
        if (preview)
            for (int lane = 0; lane < chart.Keys; lane++)
                foreach (ref readonly var note in chart.Lane(lane))
                    Schedule(note.StartMs, note.Sample.Layer);

        int length = Position(chart.EndMs + 1500);
        var blocks = new float[(Limit + Block - 1) / Block][];
        long budget = Limit * 8L;
        bool decoded = false;
        foreach (var (path, starts) in requests)
        {
            token.ThrowIfCancellationRequested();
            var ranges = starts.Select(item => item.Range).ToArray();
            decoded |= SampleRanges.Read(path, ranges, (id, offset, buffer, from, read) =>
            {
                if ((budget -= read) < 0) throw new InvalidDataException("issue.bms.overlap");
                var (start, gain, _) = starts[id];
                int at = start + offset;
                if (at > Limit - read) throw TooLong();
                length = Math.Max(length, at + read);
                for (int i = 0; i < read;)
                {
                    int index = (at + i) % Block;
                    int count = Math.Min(Block - index, read - i);
                    var dest = blocks[(at + i) / Block] ??= new float[Block];
                    for (int j = 0; j < count; j++)
                        dest[index + j] += buffer[from + i + j] * gain;
                    i += count;
                }
            }, token);
        }
        if (!decoded && (preview || requests.Count > 0))
            throw new InvalidDataException("issue.bms.decode");
        WriteWave(wave, blocks, length, token);
    }

    private static InvalidDataException TooLong() => new("issue.bms.premix");

    private static int Position(double ms) => ms is >= 0 and <= 600000
        ? 2 * (int)Math.Round(ms * Rate / 1000) : throw TooLong();


    private static void WriteWave(Stream output, float[][] blocks, int length, CancellationToken token)
    {
        using var w = new BinaryWriter(output, System.Text.Encoding.ASCII, leaveOpen: true);
        w.Write("RIFF"u8);
        w.Write(36 + length * 2);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)2);
        w.Write(Rate);
        w.Write(Rate * 4);
        w.Write((short)4);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(length * 2);
        var pcm = new short[Block];
        for (int at = 0; at < length; at += Block)
        {
            token.ThrowIfCancellationRequested();
            if (blocks[at / Block] is not { } block) continue;
            int count = Math.Min(Block, length - at);
            for (int i = 0; i < count; i++)
                pcm[i] = (short)Math.Clamp(MathF.Round(block[i] * 32768f), short.MinValue, short.MaxValue);
            output.Position = 44 + at * 2;
            output.Write(MemoryMarshal.AsBytes(pcm.AsSpan(0, count)));
        }
        output.SetLength(44 + length * 2);
    }
}
