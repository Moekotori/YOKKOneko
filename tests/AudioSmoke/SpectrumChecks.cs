using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;

internal static class SpectrumChecks
{
    internal static void Run()
    {
        foreach (int rate in new[] { 44100, 48000, 96000 })
        {
            var analyzer = new PcmSpectrum(rate, (uint)rate);
            var row = new byte[IPreviewSpectrum.Bands];
            if (analyzer.Read(0, row)) throw new Exception("Empty analyzer returned stale data");
            var pcm = new float[rate * 4];
            for (int i = 0; i < rate; i++)
            {
                int hz = i < rate / 4 ? 120 : i < rate / 2 ? 1000 : 8200;
                float amplitude = i < rate * 3 / 4 ? .25f : .125f;
                pcm[i * 2] = (float)Math.Sin(Math.Tau * hz * i / rate) * amplitude;
                pcm[i * 2 + 1] = -pcm[i * 2];
            }
            foreach (var block in pcm.Chunk(2038)) analyzer.Push(block);
            int Dominant(int ms, int expectedLevel)
            {
                if (!analyzer.Read(ms, row)) throw new Exception("Missing row");
                byte level = row.Max();
                if (Math.Abs(level - expectedLevel) > 2)
                    throw new Exception($"Unexpected level {level} at {ms} ms, expected {expectedLevel}");
                return Array.IndexOf(row, level);
            }
            if (!analyzer.Read(150, row) || row.Max() < 180) throw new Exception("Missing bass");
            int bass = Array.IndexOf(row, row.Max());
            // -12 dBFS and -18 dBFS on the same 72 dB scale in every band.
            int mid = Dominant(350, 212), high = Dominant(600, 212);
            if (bass > 14 || mid <= bass || mid >= high || high < 48 || Dominant(900, 191) != high ||
                !analyzer.Read(1060, row) || row.Max() != 0)
                throw new Exception("Wrong frequency or signal during silence");
            if (analyzer.Read(2100, row)) throw new Exception("Stale row after end of audio");
            Console.WriteLine($"{rate} Hz: bands {bass}/{mid}/{high}, levels and silence OK");
        }
    }
}
