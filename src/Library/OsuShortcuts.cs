using Realms;

namespace YokkoNeko.Library;

/// Reads a snapshot of single-key bindings. Never expose unrelated settings (e.g. login data).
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
                    "keypause" => "pause",
                    "keyquickretry" => "retry",
                    "keydecreasespeed" => "slower",
                    "keyincreasespeed" => "faster",
                    _ => null
                };
                if (id != null)
                    result[id] = line[(equals + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            }
            return result;
        }

        if (!Path.GetFileName(path).Equals("client.realm", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("issue.keys.source");
        using var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true, IsReadOnly = true });
        var lanes = new Dictionary<(int Mode, int Action), string>();
        foreach (var row in db.DynamicApi.All("KeyBinding"))
        {
            var data = row.DynamicApi;
            string? ruleset = data.Get<string?>("RulesetName");
            int action = data.Get<int>("Action");
            if (!int.TryParse(data.Get<string>("KeyCombination"), out int code) || InputKey(code) is not { } key)
                continue;
            if (ruleset == "mania" && data.Get<int?>("Variant") is int mode && mode is 4 or 7)
                lanes.TryAdd((mode, action), key);
            else if (string.IsNullOrEmpty(ruleset))
            {
                // osu.Game.Input.Bindings.GlobalAction
                string? id = action switch
                {
                    4 => "options", 8 => "mute", 10 => "retry", 14 => "faster", 15 => "slower",
                    26 => "pause", 35 => "mods", 36 => "random", _ => null
                };
                if (id != null) result.TryAdd(id, [key]);
            }
        }
        foreach (int mode in new[] { 4, 7 })
        {
            // Before lazer schema 42 the centre action was Special1 and Key1 started at 10.
            bool legacy = lanes.ContainsKey((mode, 10)) && !lanes.ContainsKey((mode, 0));
            int[] order = !legacy ? Enumerable.Range(0, mode).ToArray()
                : mode == 4 ? [10, 11, 12, 13] : [10, 11, 12, 1, 13, 14, 15];
            if (order.All(id => lanes.ContainsKey((mode, id))))
                result[$"{mode}K"] = order.Select(id => lanes[(mode, id)]).ToArray();
        }
        return result;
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
        _ => null
    };
}
