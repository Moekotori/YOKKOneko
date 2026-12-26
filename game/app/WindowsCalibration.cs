using Godot;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;

namespace YokkoNeko.App;

public partial class WindowsCalibration : Bridge.CalibrationBridge
{
    protected override IAudioEngine CreateOutput() => new NativeAudioEngine();

    public override void _Ready()
    {
#if GODOT_WINDOWS
        if (DisplayServer.GetName() != "headless")
        {
            var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
            if (handle != 0) Keyboard = new Windows.Input.RawLaneKeyboard(handle);
        }
#endif
        base._Ready();
    }
}
