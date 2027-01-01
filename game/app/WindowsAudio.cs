using YokkoNeko.Windows.Audio;

namespace YokkoNeko.App;

public partial class WindowsAudio : Bridge.AudioBridge
{
    public override void _Ready()
    {
        MixTrack = Windows.Audio.Decoding.BmsMix.Render;
        Bind(new NativeAudioEngine());
    }
}
