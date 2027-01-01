using NAudio.Wave;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Audio.Decoding;

// The producer reads this in normal PCM blocks. Each onset has a sample index,
// independent of render cadence, driver block size and fractional sample rates.
internal sealed class CalibrationStream : WaveStream
{
    private readonly byte[] pulse;
    private readonly int[] onsets = new int[OffsetMeasurement.CountIn + OffsetMeasurement.Beats];
    public override WaveFormat WaveFormat { get; }
    public override long Position { get; set; }
    public override long Length { get; }

    public CalibrationStream(int rate, float[] stereoClick)
    {
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
        int ByteAt(int ms) => (int)Math.Round(rate * (ms / 1000d)) * WaveFormat.BlockAlign;
        pulse = new byte[stereoClick.Length * sizeof(float)];
        Buffer.BlockCopy(stereoClick, 0, pulse, 0, pulse.Length);
        for (int i = 0; i < onsets.Length; i++)
            onsets[i] = ByteAt(OffsetMeasurement.FirstClickMs + i * OffsetMeasurement.IntervalMs);
        Length = ByteAt(OffsetMeasurement.EndMs + OffsetMeasurement.IntervalMs);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int start = checked((int)Position);
        int bytes = Math.Min(count, (int)Length - start);
        if (bytes <= 0) return 0;
        Array.Clear(buffer, offset, bytes);
        foreach (int onset in onsets)
        {
            if (onset >= start + bytes) break;
            int from = Math.Max(start, onset);
            int to = Math.Min(start + bytes, onset + pulse.Length);
            if (to > from) Buffer.BlockCopy(pulse, from - onset, buffer, offset + from - start, to - from);
        }
        Position += bytes;
        return bytes;
    }
}
