#if GODOT_WINDOWS
using YokkoNeko.Windows.Audio;

namespace YokkoNeko.App;

public partial class WindowsAudio : Bridge.AudioBridge
{
    public override void _Ready() => Bind(new NativeAudioEngine());
}
#endif
