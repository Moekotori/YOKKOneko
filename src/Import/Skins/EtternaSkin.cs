using System.Globalization;
using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Prefer the NoteSkin loader and use static redirection tables for missing elements.
internal sealed class EtternaSkin
{
    private readonly EtternaResources resources;
    private readonly EtternaActors actors;
    private readonly Dictionary<string, string> buttons, rotation, elements, rotateParts, hidden;
    private readonly EtternaLayers layers;
    private readonly IniSection display;

    private EtternaSkin(SkinSource source)
    {
        layers = new(source);
        display = layers.Display;
        buttons = Table("ButtonRedirs?|RedirTable");
        rotation = Table("Rotate|BaseRotZ");
        elements = Table("ElementRedirs?");
        rotateParts = Table("PartsToRotate");
        hidden = Table("Blank|Hide");
        resources = new(source, layers);
        actors = new(source, layers, resources);
    }

    private Dictionary<string, string> Table(string names)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string lua in layers.Scripts)
        {
            string body = Regex.Match(lua, @"\b(?:" + names + @")\s*=\s*\{([^}]*)\}", RegexOptions.IgnoreCase)
                .Groups[1].Value;
            foreach (Match m in Regex.Matches(body, """(?:\[\s*['"]([^'"\r\n]+)['"]\s*\]|(\w+))\s*=\s*(?:['"]([^'"]+)['"]|(-?\d+|true|false)\b)""",
                         RegexOptions.NonBacktracking | RegexOptions.IgnoreCase))
                map.TryAdd(m.Groups[1].Value + m.Groups[2].Value, m.Groups[3].Value + m.Groups[4].Value);
        }
        return map;
    }

    public static SkinDefinition Read(SkinSource source, string label)
    {
        var skin = new EtternaSkin(source);
        var names = skin.resources.Names.Concat(skin.buttons.Keys).ToArray();
        bool keyboard = names.Any(n => Regex.IsMatch(n, @"^(key[1-7]?|space|white|blue)( |$)", RegexOptions.IgnoreCase));
        bool dance = names.Any(n => Regex.IsMatch(n, @"^(down|left|up|right)( |$)", RegexOptions.IgnoreCase));
        var modes = new List<SkinMode>();
        string game = skin.layers.Game;
        if (game == "dance" || game is not ("kb7" or "beat") && (dance || !keyboard)) skin.AddMode(modes, 4);
        if (game is "kb7" or "beat" || game != "dance" && keyboard) skin.AddMode(modes, 7);
        var global = skin.layers.Global;
        return new(global.Value("Name", label), global.Value("Author"), "Etterna", modes.ToArray());
    }

    private void AddMode(List<SkinMode> modes, int keys)
    {
        actors.BeginMode();
        string[] directions = ["left", "down", "up", "right"];
        int[] angles = [90, 0, 180, -90];
        var lanes = new SkinLane[keys];
        for (int i = 0; i < keys; i++)
        {
            string button = keys == 4 ? directions[i] : $"key{i + 1}";
            string shared = keys == 4 ? "down" : i == 3 ? "space" : "key";
            string mapped = buttons.GetValueOrDefault(button, shared);
            string[] prefixes = keys == 4 ? [button, mapped, "down", "fallback", ""] :
                [button, mapped, shared, i % 2 == 0 ? "white" : "blue", "key", "bar", "fallback", ""];
            Sprite? Get(string part, bool rotate = false, bool colors = false)
            {
                if (hidden.GetValueOrDefault(part) == "true") return null;
                string element = elements.GetValueOrDefault(part, part);
                var loaded = actors.Load(button, part, i);
                foreach (string prefix in prefixes.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var image = loaded ?? actors.Element($"{prefix} {element}");
                    if (image == null) continue;
                    float degrees = 0;
                    if (rotate && !prefix.Equals(button, StringComparison.OrdinalIgnoreCase)
                        && rotateParts.GetValueOrDefault(part) != "false"
                        && !float.TryParse(rotation.GetValueOrDefault(button), CultureInfo.InvariantCulture, out degrees))
                        degrees = keys == 4 && prefix.Equals("down", StringComparison.OrdinalIgnoreCase) ? angles[i] : 0;
                    string group = part.StartsWith("hold") ? "HoldHead" : part.StartsWith("roll") ? "RollHead" : "TapNote";
                    string spacing = group + "NoteColorTextureCoordSpacing";
                    bool tinted = colors && (!display.ContainsKey(spacing + "Y") ||
                        display.Number(spacing + "Y", 0) > 0 || display.Number(spacing + "X", 0) > 0);
                    return WithColors(image, tinted) with { Rotation = degrees };
                }
                return null;
            }
            var tap = Get("tap note", true, true);
            if (tap == null && resources.Find("arrow") is { } arrow)
                tap = arrow with { Rotation = keys == 4 ? angles[i] : 0, BeatColors = true };
            var head = Get("hold head inactive", true, true) ?? Get("hold head", true, true) ?? tap;
            var body = Get("hold body inactive") ?? Get("hold body") ?? Get("hold body active");
            var tail = Get("hold tail inactive") ?? Get("hold bottomcap inactive") ?? Get("hold tail") ?? Get("hold bottomcap")
                ?? Get("hold bottomcap active");
            var key = Get("receptor", true) ?? Get("go receptor", true) ?? Get("go receptor go", true)
                ?? Get("receptor base", true) ?? Get("ready receptor", true);
            // Watari's dynamic path can leave only the stage light in a partial
            // actor. Prefer the actual key pair if neither texture was resolved.
            Sprite? held = null;
            if (resources.Texture($"_{button} Up") is { } up && resources.Texture($"_{button} Held") is { } down &&
                (key == null || resources.Code($"{button} Receptor")?.Contains("\"_\" .. button") == true &&
                 !key.Images().Any(id => id == up.Frames[0] || id == down.Frames[0])))
                (key, held) = (up, down);
            var special = new SpecialNotes(Get("tap mine", true) ?? resources.Find("mine"), Get("tap lift", true) ?? resources.Find("lift"),
                Get("roll head inactive", true, true) ?? Get("roll head", true, true),
                Get("roll body inactive") ?? Get("roll body") ?? Get("roll body active"),
                Get("roll tail inactive") ?? Get("roll bottomcap inactive") ?? Get("roll bottomcap active"),
                Get("roll head active", true, true), Get("roll body active"),
                Get("roll tail active") ?? Get("roll bottomcap active"), Get("roll explosion", true));
            var flash = Get("tap explosion bright", true) ?? Get("tap explosion dim", true) ?? Get("tap explosion", true)
                ?? Get("explosion", true);
            if (flash != null) flash = flash with { EffectDuration = Duration(flash) };
            lanes[i] = new(46, 0, 0x111a33ff, tap, head, body, tail, key,
                held ?? Get("pressed receptor", true) ?? Get("receptor tap", true) ?? (key?.Layers != null || key?.Commands != null
                    ? key : Get("rflash", true) ?? key),
                1, Get("hold body active"), Get("hold head active", true, true) ?? Get("hold active", true, true),
                Get("hold tail active") ?? Get("hold bottomcap active"), flash, Get("hold explosion", true))
                { Special = special == new SpecialNotes(null) ? null : special };
        }
        if (lanes.Any(l => l.Tap != null))
            modes.Add(new(lanes, 406, JudgementLine: false, Centered: true,
                BodyStart: display.Number("StartDrawingHoldBodyOffsetFromHead", 0, -128, 128) / 64,
                BodyStop: display.Number("StopDrawingHoldBodyOffsetFromTail", 0, -128, 128) / 64,
                Top: resources.Art("screengameplay lane cover", "lane cover", "lanecover", "lane cover top"),
                Bottom: resources.Art("lane cover bottom"))
                { Models = actors.Models, Scripts = actors.Scripts });
    }

    private static Sprite WithColors(Sprite sprite, bool colors) => sprite with
    {
        BeatColors = colors, Layers = sprite.Layers?.Select(layer => WithColors(layer, colors)).ToArray()
    };

    private static double Duration(Sprite sprite)
    {
        double seconds = .155;
        foreach (var track in sprite.Commands ?? [])
            seconds = Math.Max(seconds, track.Ops.Where(o => o.Key is "linear" or "decelerate" or "accelerate" or "sleep").Sum(o => o.X));
        foreach (var layer in sprite.Layers ?? []) seconds = Math.Max(seconds, Duration(layer));
        return Math.Min(2, seconds);
    }
}
