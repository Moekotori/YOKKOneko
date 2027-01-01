using Realms;

namespace YokkoNeko.Library;

/// Reads input bindings only. Never expose unrelated settings (e.g. login data).
public static class OsuShortcuts
{
    public static Dictionary<string, string[]> Read(string path)
    {
        var result = new Dictionary<string, string[]>();
        if (Path.GetExtension(path).Equals(".cfg", StringComparison.OrdinalIgnoreCase))
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new InvalidDataException("issue.keys.size");
            foreach (string line in File.ReadLines(path))
            {
                int equals = line.IndexOf('=');
                if (equals < 0) continue;
                string? id = line[..equals].Trim().ToLowerInvariant() switch
                {
                    "manialayouts4k" => "4K",
                    "manialayouts7k" => "7K",
                    "manialayouts9k" => "9K",
                    "keypause" => "pause",
                    "keyback" => "nav_back",
                    "keyquickretry" => "retry",
                    "keydecreasespeed" => "slower",
                    "keyincreasespeed" => "faster",
                    "keytogglemods" or "keymodselect" => "mods",
                    "keyrandom" or "keyrandombeatmap" => "random",
                    "keytogglesettings" or "keyoptions" => "options",
                    "keytogglemute" or "keymute" => "mute",
                    "keytogglebeatmapoptions" => "beatmap_options",
                    "keytoggleingameinterface" or "keytogglehud" => "toggle_hud",
                    "keytogglescoreboard" or "keytoggleingameleaderboard" => "board",
                    "keyincreaseoffset" => "offset_up",
                    "keydecreaseoffset" => "offset_down",
                    "keyskip" => "skip",
                    "keyquickexit" => "quick_exit",
                    "keymusicplay" => "music_play",
                    "keymusicnext" => "next",
                    "keymusicprev" => "previous",
                    "keyincreasevolume" => "volume_up",
                    "keydecreasevolume" => "volume_down",
                    _ => null
                };
                if (id == null) continue;
                string value = line[(equals + 1)..].Trim();
                if (id.EndsWith('K'))
                {
                    var layout = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < layout.Length; i++)
                    {
                        var keys = layout[i].Split('|', StringSplitOptions.RemoveEmptyEntries);
                        if (keys.Length == 0) continue;
                        layout[i] = keys[0];
                        Additional(result, id, i, keys);
                    }
                    result[id] = layout;
                }
                else
                    foreach (var binding in value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                        Add(result, id, binding.Replace(", ", "+").Replace(" + ", "+"));
            }
            return result;
        }

        if (!LibraryPaths.IsLazerDatabase(path) || !File.Exists(path))
            throw new InvalidDataException("issue.keys.source");
        using var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true, IsReadOnly = true });
        return Read(db);
    }

    internal static Dictionary<string, string[]> Read(Realm db)
    {
        var result = new Dictionary<string, string[]>();
        var lanes = new Dictionary<(int Mode, int Action), List<string>>();
        foreach (var row in db.DynamicApi.All("KeyBinding"))
        {
            var data = row.DynamicApi;
            string? ruleset = data.Get<string?>("RulesetName");
            int action = data.Get<int>("Action");
            if (Combination(data.Get<string>("KeyCombination")) is not { } key) continue;
            if (ruleset == "mania" && data.Get<int?>("Variant") is int mode && mode is 4 or 7 or 9)
            {
                if (key.Contains('+')) continue;
                if (!lanes.TryGetValue((mode, action), out var bindings)) lanes[(mode, action)] = bindings = [];
                if (!bindings.Contains(key)) bindings.Add(key);
            }
            else if (string.IsNullOrEmpty(ruleset))
            {
                // osu.Game.Input.Bindings.GlobalAction
                string? id = action switch
                {
                    4 => "options", 5 => "download", 6 => "volume_up", 7 => "volume_down",
                    8 => "mute", 9 => "skip", 10 => "retry", 13 when key != "Escape" => "nav_back",
                    14 => "faster", 15 => "slower", 17 => "quick_exit", 18 => "next", 19 => "previous",
                    20 => "music_play", 24 => "go_home", 26 => "pause", 33 => "replay_pause",
                    34 => "toggle_hud", 35 => "mods", 36 => "random", 37 => "undo_random",
                    38 => "beatmap_options", 45 => "seek_forward", 46 => "seek_back",
                    54 => "prev_set", 55 => "next_set", 56 => "clear_mods", 59 => "profile",
                    65 => "replay_menu", 66 => "board", 68 => "offset_up", 69 => "offset_down",
                    70 => "step_forward", 71 => "step_back", 72 => "rate_up", 73 => "rate_down",
                    _ => null
                };
                if (id != null) Add(result, id, key);
            }
        }
        foreach (int mode in new[] { 4, 7, 9 })
        {
            // Before lazer schema 42 the centre action was Special1 and Key1 started at 10.
            bool legacy = lanes.ContainsKey((mode, 10)) && !lanes.ContainsKey((mode, 0));
            int[] order = !legacy ? Enumerable.Range(0, mode).ToArray()
                : mode == 4 ? [10, 11, 12, 13] : mode == 7 ? [10, 11, 12, 1, 13, 14, 15]
                : [10, 11, 12, 13, 1, 14, 15, 16, 17];
            if (order.All(id => lanes.ContainsKey((mode, id))))
            {
                result[$"{mode}K"] = order.Select(id => lanes[(mode, id)][0]).ToArray();
                for (int i = 0; i < order.Length; i++)
                    Additional(result, $"{mode}K", i, lanes[(mode, order[i])]);
            }
        }
        return result;
    }

    private static void Add(Dictionary<string, string[]> result, string id, string key)
    {
        if (!result.TryGetValue(id, out var row)) result[id] = [key];
        else if (!row.Contains(key, StringComparer.OrdinalIgnoreCase) && row.Length < 64)
            result[id] = [.. row, key];
    }

    private static void Additional(Dictionary<string, string[]> result, string id, int lane, IList<string> keys)
    {
        if (keys.Count < 2) return;
        bool center = id == "7K" && lane == 3;
        if (center) result["center_alt"] = [keys[1]];
        foreach (var key in keys.Skip(center ? 2 : 1)) Add(result, $"{id}:{lane}", key);
    }

    private static string? Combination(string text)
    {
        string? key = null;
        string prefix = "";
        foreach (string item in text.Split(','))
        {
            if (!int.TryParse(item, out int code)) return null;
            switch (code)
            {
                case 1 or 2 or 263 or 264: prefix += "Shift+"; break;
                case 3 or 4 or 265 or 266: prefix += "Ctrl+"; break;
                case 5 or 6 or 267 or 268: prefix += "Alt+"; break;
                default:
                    if (key != null || (key = InputKey(code)) == null) return null;
                    break;
            }
        }
        return key == null ? null : prefix + key;
    }

    // osu.Framework.Input.Bindings.InputKey values in KeyCombination, not Windows virtual keys.
    private static string? InputKey(int code) => code switch
    {
        >= 10 and <= 33 => $"F{code - 9}",
        45 => "Up", 46 => "Down", 47 => "Left", 48 => "Right",
        49 => "Enter", 50 => "Escape", 51 => "Space", 52 => "Tab", 53 => "Backspace",
        54 => "Insert", 55 => "Delete", 56 => "PageUp", 57 => "PageDown", 58 => "Home", 59 => "End",
        >= 67 and <= 76 => $"NumPad{code - 67}",
        77 => "Divide", 78 => "Multiply", 79 => "Subtract", 80 => "Add", 81 => "Decimal", 82 => "KpEnter",
        >= 83 and <= 108 => ((char)('A' + code - 83)).ToString(),
        >= 109 and <= 118 => (code - 109).ToString(),
        >= 119 and <= 129 => "`-=[];',./\\"[code - 119].ToString(),
        132 => "MouseLeft", 133 => "MouseMiddle", 134 => "MouseRight",
        135 => "XButton1", 136 => "XButton2",
        145 => "WheelUp", 146 => "WheelDown", 147 => "WheelRight", 148 => "WheelLeft",
        256 => "VolumeMute", 257 => "MediaPlay", 258 => "MediaStop",
        259 => "VolumeUp", 260 => "VolumeDown", 261 => "MediaPrevious", 262 => "MediaNext",
        _ => null
    };
}
