using System.Runtime.InteropServices;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Audio.Decoding;

// A seekable backing track for the normal transport. Worker thread only.
// Decode each referenced file once, scattering blocks to the requested sample positions.
public static class BmsMix
{
    private const int Rate = 48000;
    private const int Block = 32768; // interleaved stereo samples
    private const int Limit = Rate * 2 * 600;

    public static void Render(PlayChart chart, string[] paths, Stream wave, bool preview, CancellationToken token)
    {
        var requests = new Dictionary<string, List<(int At, float Gain)>>(StringComparer.OrdinalIgnoreCase);
        var samples = chart.Samples;
        void Schedule(double ms, int layer)
        {
            if (layer <= 0) return;
            var sample = samples.Layers[layer - 1];
            string path = paths[sample.File];
            if (path.Length == 0) return;
            if (!requests.TryGetValue(path, out var starts)) requests.Add(path, starts = []);
            starts.Add((Position(ms), sample.Volume / 100f));
        }

        foreach (var cue in samples.Cues) Schedule(cue.At, cue.Layer);
        if (preview)
            for (int lane = 0; lane < chart.Keys; lane++)
                foreach (ref readonly var note in chart.Lane(lane))
                    Schedule(note.StartMs, note.Sample.Layer);

        int length = Position(chart.EndMs + 1500);
        var blocks = new float[(Limit + Block - 1) / Block][];
        var buffer = new float[8192];
        long budget = Limit * 8L;
        bool decoded = false;
        foreach (var (path, starts) in requests)
        {
            token.ThrowIfCancellationRequested();
            using var source = Open(path);
            if (source == null) continue;
            int offset = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                int read = source.Read(buffer);
                if (read <= 0) break;
                if ((budget -= (long)read * starts.Count) < 0)
                    throw new InvalidDataException("BMS 混音重叠采样过多");
                decoded = true;
                foreach (var (start, gain) in starts)
                {
                    int at = start + offset;
                    if (at > Limit - read) throw TooLong();
                    length = Math.Max(length, at + read);
                    for (int i = 0; i < read;)
                    {
                        int index = (at + i) % Block;
                        int count = Math.Min(Block - index, read - i);
                        var dest = blocks[(at + i) / Block] ??= new float[Block];
                        for (int j = 0; j < count; j++)
                            dest[index + j] += buffer[i + j] * gain;
                        i += count;
                    }
                }
                offset += read;
            }
        }
        if (!decoded && (preview || requests.Count > 0))
            throw new InvalidDataException("BMS 音频无法解码");
        WriteWave(wave, blocks, length, token);
    }

    private static InvalidDataException TooLong() => new("BMS 预混音超过 10 分钟");

    private static int Position(double ms) => ms is >= 0 and <= 600000
        ? 2 * (int)Math.Round(ms * Rate / 1000) : throw TooLong();

    private static DecodedAudioSource? Open(string path)
    {
        try { return DecodedAudioSource.Open(path, outputSampleRate: Rate); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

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
