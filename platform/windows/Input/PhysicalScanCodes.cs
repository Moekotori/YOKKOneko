using Godot;

namespace YokkoNeko.Windows.Input;

// Godot physical keys use US positions independent of the active layout.
// Keep the E0 prefix in the high half of the lookup table. For example,
// keypad 4 and Left share a make code but must never share a lane.
internal static class PhysicalScanCodes
{
    private const int Extended = 128;
    internal const int Count = Extended * 2;

    internal static int Packet(ushort scan, ushort flags)
    {
        if (scan >= Extended || (flags & 4) != 0) return -1; // E1 (Pause)
        if ((flags & 2) == 0) return scan;
        return scan switch
        {
            0x3a or 0x4e => 0x4e, 0x4a or 0x4c => scan,
            _ => Extended | scan
        };
    }

    internal static int Binding(int key)
    {
        if (key is >= 32 and <= 126)
        {
            char c = (char)key;
            int index = "1234567890-=".IndexOf(c);
            if (index >= 0) return 2 + index;
            index = "QWERTYUIOP[]".IndexOf(c);
            if (index >= 0) return 16 + index;
            index = "ASDFGHJKL;'".IndexOf(c);
            if (index >= 0) return 30 + index;
            index = "ZXCVBNM,./".IndexOf(c);
            if (index >= 0) return 44 + index;
            return c switch { ' ' => 57, (char)96 => 41, '\\' => 43, _ => -1 };
        }

        return (Key)key switch
        {
            Key.Backspace => 0x0e, Key.Tab => 0x0f, Key.Enter => 0x1c, Key.Section => 0x56,
            >= Key.F1 and <= Key.F10 => 0x3b + key - (int)Key.F1,
            Key.F11 => 0x57, Key.F12 => 0x58,
            >= Key.F13 and <= Key.F23 => 0x64 + key - (int)Key.F13,
            Key.F24 => 0x76,
            Key.KpMultiply => 0x37, Key.KpSubtract => 0x4a, Key.KpAdd => 0x4e,
            Key.KpDivide => Extended | 0x35, Key.KpEnter => Extended | 0x1c,
            Key.Kp7 => 0x47, Key.Kp8 => 0x48, Key.Kp9 => 0x49,
            Key.Kp4 => 0x4b, Key.Kp5 => 0x4c, Key.Kp6 => 0x4d,
            Key.Kp1 => 0x4f, Key.Kp2 => 0x50, Key.Kp3 => 0x51,
            Key.Kp0 => 0x52, Key.KpPeriod => 0x53,
            Key.Home => Extended | 0x47, Key.Up => Extended | 0x48, Key.Pageup => Extended | 0x49,
            Key.Left => Extended | 0x4b, Key.Right => Extended | 0x4d,
            Key.End => Extended | 0x4f, Key.Down => Extended | 0x50, Key.Pagedown => Extended | 0x51,
            Key.Insert => Extended | 0x52, Key.Delete => Extended | 0x53,
            _ => -1
        };
    }
}
