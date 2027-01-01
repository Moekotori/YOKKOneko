using Godot;

namespace YokkoNeko.Bridge;

// Reserved range in the shortcut file. Godot modifier bits stay outside the base code.
internal static class PointerKeys
{
    private const int First = 0x7f0000;
    internal static int Code(MouseButton button) => First + (int)button;
    internal static string Caption(int code) => (MouseButton)(code - First) switch
    {
        MouseButton.Left => "M1", MouseButton.Right => "M2", MouseButton.Middle => "M3",
        MouseButton.Xbutton1 => "M4", MouseButton.Xbutton2 => "M5",
        MouseButton.WheelUp => "MW↑", MouseButton.WheelDown => "MW↓",
        MouseButton.WheelLeft => "MW←", MouseButton.WheelRight => "MW→",
        _ => ""
    };
}
