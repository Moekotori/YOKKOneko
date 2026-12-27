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
    private static int KeyCode(string token)
    {
        string name = token.ToUpperInvariant();
        if (name.Length == 1 && name[0] is >= ' ' and <= '~') return name[0];
        if (name.Length == 2 && name[0] == 'D' && char.IsAsciiDigit(name[1])) return name[1];
        if (name.StartsWith("NUMPAD") && name.Length == 7 && char.IsAsciiDigit(name[6]))
            return (int)Key.Kp0 + name[6] - '0';
        return name switch
        {
            "OEM1" or "OEMSEMICOLON" or "SEMICOLON" => ';',
            "OEM2" or "OEMQUESTION" or "SLASH" => '/',
            "OEM3" or "OEMTILDE" or "TILDE" => '`',
            "OEM4" or "OEMOPENBRACKETS" => '[',
            "OEM5" or "OEMPIPE" or "BACKSLASH" => '\\',
            "OEM6" or "OEMCLOSEBRACKETS" => ']',
            "OEM7" or "OEMQUOTES" or "QUOTE" => '\'',
            "OEMMINUS" => '-', "OEMPLUS" => '=', "OEMCOMMA" => ',', "OEMPERIOD" => '.',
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
