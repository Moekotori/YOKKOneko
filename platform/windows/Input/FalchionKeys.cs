using Godot;

namespace YokkoNeko.Windows.Input;

// M705 switch positions are neither scan codes nor USB keyboard usages.
internal static class FalchionKeys
{
    internal static int Position(int key)
    {
        if (key is >= 32 and <= 126)
        {
            char c = (char)key;
            int i = "`1234567890-=".IndexOf(c);
            if (i >= 0) return 1 + i;
            i = "QWERTYUIOP[]\\".IndexOf(c);
            if (i >= 0) return 17 + i;
            i = "ASDFGHJKL;'".IndexOf(c);
            if (i >= 0) return 31 + i;
            i = "ZXCVBNM,./".IndexOf(c);
            if (i >= 0) return 46 + i;
            return c == ' ' ? 61 : 0;
        }
        return (Key)key switch
        {
            Key.Backspace => 15, Key.Tab => 16, Key.Enter => 43, Key.Section => 45,
            Key.Insert => 75, Key.Delete => 76, Key.Left => 79, Key.Home => 80,
            Key.End => 81, Key.Up => 83, Key.Down => 84, Key.Pageup => 85,
            Key.Pagedown => 86, Key.Right => 89, Key.Escape => 110,
            >= Key.F1 and <= Key.F12 => 112 + key - (int)Key.F1,
            _ => 0
        };
    }
}
