#if GODOT_WINDOWS
using Godot;
using YokkoNeko.Windows.Input;
using YokkoNeko.Windows.Video;
#endif

namespace YokkoNeko.App;

// The gameplay scene can also be opened directly without the home screen.
public partial class WindowsRound : Bridge.PlayBridge
{
    public override void _Ready()
    {
#if GODOT_WINDOWS
        OpenVideo = MediaFoundationVideo.Open;
        if (!DisplayServer.GetName().Equals("headless", System.StringComparison.OrdinalIgnoreCase))
        {
            var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
            if (handle != 0) Keyboard = new RawLaneKeyboard(handle);
            StateChanged += UpdateLatency;
        }
#elif GODOT_MOBILE
        OpenVideo = static path => new Mobile.Video.MobileVideo(path);
#endif
        base._Ready();
    }

#if GODOT_WINDOWS
    private readonly GameplayGc gc = new();

    private void UpdateLatency(string state, string message) =>
        gc.SetPlaying(state == "playing" && ManualInput());

    public override void _ExitTree()
    {
        StateChanged -= UpdateLatency;
        gc.SetPlaying(false);
        base._ExitTree();
    }
#endif
}
