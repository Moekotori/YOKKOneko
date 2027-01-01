using NAudio.Wave;

namespace YokkoNeko.Windows.Audio.Decoding;

// Feed silence through the normal device clock and rate controls. Even a sparse
// multi-day timeline costs only the producer's current PCM block.
internal sealed class VirtualTrackStream(int rate, int durationMs) : WaveStream
{
    public override WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
    public override long Length { get; } = ((long)rate * durationMs / 1000) * (2 * sizeof(float));
    public override long Position { get; set; }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (Position >= Length) return 0;
        int bytes = (int)Math.Min(Length - Position, count);
        Array.Clear(buffer, offset, bytes);
        Position += bytes;
        return bytes;
    }
}
