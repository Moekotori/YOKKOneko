using Godot;

namespace YokkoNeko.App;

public partial class WindowsKeyProbe : Bridge.KeyProbeBridge
{
    public bool FalchionConnected { get; private set; }

    public override void _Ready()
    {
#if GODOT_WINDOWS
        if (DisplayServer.GetName() != "headless")
        {
            var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
            if (handle != 0) Keyboard = new Windows.Input.RawLaneKeyboard(handle);
            FalchionConnected = Windows.Input.KeyboardModels.FalchionAce75() != null;
            if (FalchionConnected)
                GetNode<Bridge.KeyTravelBridge>("Travel").Open =
                    (keys, selected) => new Windows.Input.FalchionMonitor(keys, selected);
        }
#endif
        base._Ready();
    }
}
