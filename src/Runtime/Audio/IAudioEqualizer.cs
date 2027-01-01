namespace YokkoNeko.Runtime.Audio;

public interface IAudioEqualizer
{
    void SetEqualizer(int bassDb, int midDb, int trebleDb);
}
