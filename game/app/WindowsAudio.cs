using YokkoNeko.Windows.Audio;
#if GODOT_WINDOWS
using YokkoNeko.Windows.Input;
#endif
using YokkoNeko.Gameplay;
using Godot;

namespace YokkoNeko.App;

public partial class WindowsAudio : Bridge.AudioBridge
{
    public override void _Ready()
    {
        MixTrack = Windows.Audio.Decoding.BmsMix.Render;
        Bind(new NativeAudioEngine());
    }

    public void BindKeyboard(PlayField field)
    {
#if GODOT_WINDOWS
        if (DisplayServer.GetName().Equals("headless", System.StringComparison.OrdinalIgnoreCase)) return;
        var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (handle != 0) field.ConnectKeyboard(new RawLaneKeyboard(handle));
#endif
    }
}
