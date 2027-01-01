namespace YokkoNeko.Runtime.Audio;

public interface IPreviewSpectrum
{
    const int Bands = 67;

    // One byte per band, low to high. -72 dBFS or below is 0, full scale is 255.
    bool ReadSpectrum(Span<byte> destination);
}
