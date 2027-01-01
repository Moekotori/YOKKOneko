using Godot;
#if GODOT_WINDOWS
using System;
using System.Threading.Tasks;
using YokkoNeko.Library;
#endif

namespace YokkoNeko.Bridge;

public partial class ShortcutImport : Node
{
    [Signal] public delegate void LoadedEventHandler(Godot.Collections.Dictionary bindings, string problem);

    public async void ReadProfile(string path)
    {
#if GODOT_WINDOWS
        var snapshot = new Godot.Collections.Dictionary();
        string problem = "";
        try
        {
            var rows = await Task.Run(() => OsuShortcuts.Read(path));
            foreach (var (id, keys) in rows)
                snapshot[id] = Array.ConvertAll(keys, KeyCode);
        }
        catch (Exception ex)
        {
            problem = Runtime.FailureReason.Describe(ex);
            IssueLog.Warn(problem);
        }
        if (IsInstanceValid(this) && IsInsideTree()) EmitSignal(SignalName.Loaded, snapshot, problem);
#else
        await System.Threading.Tasks.Task.CompletedTask;
        EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary(), "issue.system.unavailable");
#endif
    }

#if GODOT_WINDOWS
    internal static int KeyCode(string token)
    {
        var parts = token.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 1) return Single(token);
        int modifiers = 0;
        foreach (var part in parts[..^1])
        {
            int mask = part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => (int)KeyModifierMask.MaskCtrl,
                "ALT" => (int)KeyModifierMask.MaskAlt,
                "SHIFT" => (int)KeyModifierMask.MaskShift,
                _ => 0
            };
            if (mask == 0 || (modifiers & mask) != 0) return 0;
            modifiers |= mask;
        }
        int key = Single(parts[^1]);
        return key == 0 || key == (int)Key.Unknown ? 0 : key | modifiers;
    }

    private static int Single(string token)
    {
        string name = token.ToUpperInvariant();
        if (name.Length == 1 && name[0] is >= ' ' and <= '~') return name[0];
        if (name.Length == 0 || name.Contains('+')) return 0;
        if (name.Length == 2 && name[0] == 'D' && char.IsAsciiDigit(name[1])) return name[1];
        if (name.StartsWith("NUMPAD") && name.Length == 7 && char.IsAsciiDigit(name[6]))
            return (int)Key.Kp0 + name[6] - '0';
        return name switch
        {
            "MOUSELEFT" or "LBUTTON" or "MOUSE1" or "M1" or "LEFTBUTTON" => PointerKeys.Code(MouseButton.Left),
            "MOUSERIGHT" or "RBUTTON" or "MOUSE2" or "M2" or "RIGHTBUTTON" => PointerKeys.Code(MouseButton.Right),
            "MOUSEMIDDLE" or "MBUTTON" or "MOUSE3" or "M3" or "MIDDLEBUTTON" => PointerKeys.Code(MouseButton.Middle),
            "XBUTTON1" or "MOUSE4" or "M4" or "EXTRAMOUSEBUTTON1" => PointerKeys.Code(MouseButton.Xbutton1),
            "XBUTTON2" or "MOUSE5" or "M5" or "EXTRAMOUSEBUTTON2" => PointerKeys.Code(MouseButton.Xbutton2),
            "MOUSEWHEELUP" or "WHEELUP" => PointerKeys.Code(MouseButton.WheelUp),
            "MOUSEWHEELDOWN" or "WHEELDOWN" => PointerKeys.Code(MouseButton.WheelDown),
            "MOUSEWHEELLEFT" or "WHEELLEFT" => PointerKeys.Code(MouseButton.WheelLeft),
            "MOUSEWHEELRIGHT" or "WHEELRIGHT" => PointerKeys.Code(MouseButton.WheelRight),
            "VOLUMEMUTE" => (int)Key.Volumemute, "VOLUMEUP" => (int)Key.Volumeup, "VOLUMEDOWN" => (int)Key.Volumedown,
            "MEDIAPLAY" or "MEDIAPLAYPAUSE" => (int)Key.Mediaplay, "MEDIASTOP" => (int)Key.Mediastop,
            "MEDIAPREVIOUS" or "MEDIAPREVIOUSTRACK" => (int)Key.Mediaprevious, "MEDIANEXT" or "MEDIANEXTTRACK" => (int)Key.Medianext,
            "OEM1" or "OEMSEMICOLON" or "SEMICOLON" => ';',
            "OEM2" or "OEMQUESTION" or "SLASH" => '/',
            "OEM3" or "OEMTILDE" or "TILDE" => '`',
            "OEM4" or "OEMOPENBRACKETS" => '[',
            "OEM5" or "OEMPIPE" or "BACKSLASH" => '\\',
            "OEM6" or "OEMCLOSEBRACKETS" => ']',
            "OEM7" or "OEMQUOTES" or "QUOTE" => '\'',
            "OEMMINUS" or "MINUS" => '-', "OEMPLUS" or "PLUS" => '=',
            "OEMCOMMA" or "COMMA" => ',', "OEMPERIOD" or "PERIOD" => '.',
            "DIVIDE" => (int)Key.KpDivide, "MULTIPLY" => (int)Key.KpMultiply,
            "SUBTRACT" => (int)Key.KpSubtract, "ADD" => (int)Key.KpAdd,
            "DECIMAL" => (int)Key.KpPeriod, "KPENTER" => (int)Key.KpEnter,
            "ESC" => (int)Key.Escape, "RETURN" => (int)Key.Enter, "BACK" => (int)Key.Backspace,
            "NEXT" => (int)Key.Pagedown, "PRIOR" => (int)Key.Pageup,
            _ => (int)OS.FindKeycodeFromString(token)
        };
    }
#endif
}
