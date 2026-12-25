#if GODOT_WINDOWS
using YokkoNeko.Windows.Video;
#endif

namespace YokkoNeko.App;

// The gameplay scene can also be opened directly without the home screen.
public partial class WindowsRound : Bridge.PlayBridge
{
    public override void _Ready()
    {
#if GODOT_WINDOWS
        OpenVideo = static path => new MediaFoundationVideo(path);
#endif
        base._Ready();
    }
}
