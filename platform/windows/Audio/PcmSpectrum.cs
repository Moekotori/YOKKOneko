using NAudio.Dsp;

namespace YokkoNeko.Windows.Audio;

// One producer on the decode worker, one reader on the UI thread. Never runs on the device callback.
internal sealed class PcmSpectrum
{
    private const int Bands = IPreviewSpectrum.Bands;
    private const int Fps = 60;
    private readonly int rate, order, size;
    private readonly int[] edges = new int[Bands + 1];
    private readonly float[] window;
    private readonly float powerScale;
    private readonly Complex[] history, fft;
    private readonly byte[] rows;
    private readonly long[] stamps;
    private long samples, frame;

    internal PcmSpectrum(int sampleRate, uint bufferedFrames)
    {
        rate = sampleRate;
        order = Math.Clamp((int)Math.Round(Math.Log2(rate * 0.085)), 10, 14);
        size = 1 << order;
        history = new Complex[size];
        fft = new Complex[size];
        window = new float[size];
        double windowPower = 0;
        for (int i = 0; i < size; i++)
        {
            window[i] = (float)FastFourierTransform.HannWindow(i, size);
            windowPower += window[i] * window[i];
        }
        // NAudio's forward FFT divides by N. A full-scale sine on both channels
        // has unit combined mean-square power before windowing.
        powerScale = (float)(size / windowPower);
        for (int i = 0; i <= Bands; i++)
        {
            double hz = 30 + 165 * (Math.Pow(1 + (Math.Min(16000, rate * .47) - 30) / 165, i / (double)Bands) - 1);
            edges[i] = Math.Min(size / 2, Math.Max(i == 0 ? 1 : edges[i - 1] + 1, (int)Math.Round(hz * size / rate)));
        }
        // Cover the full decode lead plus device latency, independent of the length of the file.
        stamps = new long[2 * Fps + (int)((long)bufferedFrames * Fps / rate)];
        rows = new byte[stamps.Length * Bands];
    }

    internal void Push(ReadOnlySpan<float> stereo)
    {
        for (int i = 0; i < stereo.Length; i += 2)
        {
            // Pack left and right into one complex FFT. Opposite polarities must not cancel.
            history[(int)samples & (size - 1)] = new Complex { X = stereo[i], Y = stereo[i + 1] };
            samples++;
            if (samples * Fps >= (frame + 1) * rate)
            {
                Analyze();
                frame++;
            }
        }
    }

    private void Analyze()
    {
        for (int i = 0; i < size; i++)
        {
            var s = history[((int)samples + i) & (size - 1)];
            fft[i].X = s.X * window[i];
            fft[i].Y = s.Y * window[i];
        }
        FastFourierTransform.FFT(true, order, fft);
        int slot = (int)(frame % stamps.Length);
        int offset = slot * Bands;
        Interlocked.Exchange(ref stamps[slot], 0);
        for (int b = 0; b < Bands; b++)
        {
            float power = 0;
            for (int k = edges[b]; k < edges[b + 1]; k++)
                power += Power(fft[k]) + Power(fft[size - k]);
            float db = 10 * MathF.Log10(Math.Max(power * powerScale, 1e-12f));
            rows[offset + b] = (byte)MathF.Round(Math.Clamp(1 + db / 72, 0, 1) * 255);
        }
        Volatile.Write(ref stamps[slot], frame + 1);
    }

    private static float Power(Complex v) => v.X * v.X + v.Y * v.Y;

    internal bool Read(double elapsedMs, Span<byte> destination)
    {
        if (elapsedMs < 0 || !double.IsFinite(elapsedMs)) return false;
        double current = elapsedMs * Fps / 1000;
        // Row zero ends at 1/Fps. Match the centre of the window to the output clock.
        long nearest = (long)Math.Round(current + size * Fps / (2.0 * rate)) - 1;
        for (long row = nearest; row >= Math.Max(0, (long)current - 1); row--)
        {
            int slot = (int)(row % stamps.Length);
            if (Volatile.Read(ref stamps[slot]) != row + 1) continue;
            rows.AsSpan(slot * Bands, Bands).CopyTo(destination);
            Thread.MemoryBarrier();
            return Volatile.Read(ref stamps[slot]) == row + 1;
        }
        return false;
    }
}
