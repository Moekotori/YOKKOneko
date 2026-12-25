using System.Globalization;
using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Read only literal metadata. No script, expression or actor command is evaluated.
internal sealed class EtternaSkin
{
    private static readonly Regex Grid = new(@"(?:^| )(\d{1,2})x(\d{1,2})(?: |$)", RegexOptions.IgnoreCase);
    private readonly SkinSource source;
    private readonly Dictionary<string, string> actors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> theme = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> redirects = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AtlasAnimation> animations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> buttons, rotation, elements, rotateParts;
    private readonly IniSection display;

    private static string Normalize(string name) =>
        string.Join(" ", name.Trim().TrimStart('_').Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private EtternaSkin(SkinSource source)
    {
        this.source = source;
        var metrics = IniSection.Parse(source.Text("metrics.ini"));
        display = metrics.FirstOrDefault(s => s.Name == "notedisplay") ?? new("");
        string lua = Regex.Replace(source.Text("NoteSkin.lua"), @"--[^\r\n]*", "");
        buttons = Table(lua, "ButtonRedir|RedirTable");
        rotation = Table(lua, "Rotate");
        elements = Table(lua, "ElementRedir");
        rotateParts = Table(lua, "PartsToRotate");
        foreach (string path in source.ThemeNames.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
            string stem = Normalize(Path.GetFileNameWithoutExtension(path)).Split('(')[0].Trim();
            if (stem == "default") stem = Normalize(Path.GetFileName(Path.GetDirectoryName(path)) ?? "");
            theme.TryAdd(stem, path);
        }
        foreach (var path in source.Names.OrderBy(x => x.Length))
        {
            string stem = Normalize(Path.GetFileNameWithoutExtension(path));
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".lua")
            {
                actors.TryAdd(stem, path);
                continue;
            }
            if (ext is ".redir" or ".sprite")
            {
                var text = source.Text(path);
                var info = ext == ".sprite" ? IniSection.Parse(text).FirstOrDefault(s => s.Value("Texture").Length > 0) : null;
                if (info != null && EtternaAnimation.Table(info) is { } animation) animations[stem] = animation;
                var target = ext == ".sprite" ? info?.Value("Texture") : text.Split('\n')[0].Trim();
                if (!string.IsNullOrEmpty(target)) redirects[stem] = Normalize(Path.GetFileNameWithoutExtension(target));
                continue;
            }
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
            var grid = Grid.Match(stem);
            int cols = grid.Success ? Math.Clamp(int.Parse(grid.Groups[1].Value), 1, 64) : 1;
            int rows = grid.Success ? Math.Clamp(int.Parse(grid.Groups[2].Value), 1, 64) : 1;
            string key = Grid.Replace(stem, " ").Split('(')[0].Trim();
            var image = new Sprite([source.Asset(path)], Columns: cols, Rows: rows);
            images.TryAdd(key, image);
            images.TryAdd(stem, image);
        }
    }

    private Sprite? Art(params string[] names)
    {
        foreach (string name in names)
        {
            if (theme.TryGetValue(name, out var path)) return new([source.ThemeAsset(path)]);
            if (images.TryGetValue(name, out var local)) return local;
        }
        return null;
    }

    private SkinMenus Menus() => new(
        Art("screenselectmusic background", "screentitlemenu background", "menu-background"),
        Art("musicwheelitem song normalpart", "menu-button-background"), Art("menu-back"),
        Art("screenpause overlay", "screenpause background", "screengameplay pause", "pause-overlay"),
        Art("pause-continue"), Art("pause-retry"), Art("pause-back"),
        Art("screenevaluation background", "screenevaluationstage background", "ranking-panel"),
        Art("screenevaluation header", "ranking-title"), Art("ranking-retry"), null, null);

    private static Dictionary<string, string> Table(string lua, string names)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string body = Regex.Match(lua, @"\b(?:" + names + @")\s*=\s*\{([^}]*)\}", RegexOptions.IgnoreCase)
            .Groups[1].Value;
        foreach (Match m in Regex.Matches(body, """(?:\[['"]([^'"\r\n]+)['"]\]|(\w+))\s*=\s*(?:['"]([^'"]+)['"]|(-?\d+|true|false)\b)""",
                     RegexOptions.NonBacktracking | RegexOptions.IgnoreCase))
            map[m.Groups[1].Value + m.Groups[2].Value] = m.Groups[3].Value + m.Groups[4].Value;
        return map;
    }

    public static SkinDefinition Read(SkinSource source, string label)
    {
        var skin = new EtternaSkin(source);
        var names = skin.images.Keys.Concat(skin.redirects.Keys).Concat(skin.actors.Keys).Concat(skin.buttons.Keys).ToArray();
        bool keyboard = names.Any(n => Regex.IsMatch(n, @"^(key[1-7]?|space|white|blue)( |$)", RegexOptions.IgnoreCase));
        bool dance = names.Any(n => Regex.IsMatch(n, @"^(down|left|up|right)( |$)", RegexOptions.IgnoreCase));
        var modes = new List<SkinMode>();
        if (dance || !keyboard) skin.AddMode(modes, 4);
        if (keyboard) skin.AddMode(modes, 7);
        return new(label, "", "Etterna", modes.ToArray());
    }

    private Sprite? Find(string name)
    {
        string key = Normalize(name);
        AtlasAnimation? animation = null;
        Sprite Use(Sprite value) => animation != null && animation.Cells.All(c => c < value.Columns * value.Rows)
            ? value with { Animation = animation } : value;
        for (int i = 0; i < 12; i++)
        {
            animation ??= animations.GetValueOrDefault(key);
            if (images.TryGetValue(key, out var sprite) && !actors.ContainsKey(key)) return Use(sprite);
            if (redirects.TryGetValue(key, out var next)) { key = next; continue; }
            // Common actor files refer to a separate texture, e.g. "_arrow 1x8".
            if (!actors.TryGetValue(key, out var actor)) break;
            string code = Regex.Replace(source.Text(actor), @"--[^\r\n]*", "");
            animation ??= EtternaAnimation.Actor(code);
            foreach (Match m in Regex.Matches(code, """GetPath\s*\(\s*['"]([^'"\r\n]+)['"]\s*,\s*['"]([^'"\r\n]*)['"]""",
                         RegexOptions.NonBacktracking | RegexOptions.IgnoreCase))
                if (images.TryGetValue(Normalize(m.Groups[1].Value + " " + m.Groups[2].Value), out var named))
                    return Use(named);
            foreach (Match m in Regex.Matches(code, """['"]([^'"\r\n]+)['"]""", RegexOptions.NonBacktracking))
                if (images.TryGetValue(Normalize(Path.GetFileNameWithoutExtension(m.Groups[1].Value)), out var texture))
                    return Use(texture);
            if (sprite != null) return Use(sprite);
            break;
        }
        return null;
    }

    private void AddMode(List<SkinMode> modes, int keys)
    {
        string[] directions = ["left", "down", "up", "right"];
        int[] angles = [90, 0, 180, -90];
        var lanes = new SkinLane[keys];
        for (int i = 0; i < keys; i++)
        {
            string button = keys == 4 ? directions[i] : $"key{i + 1}";
            string shared = keys == 4 ? "down" : i == 3 ? "space" : "key";
            string mapped = buttons.GetValueOrDefault(button, shared);
            string[] prefixes = keys == 4 ? [button, mapped, "down", "fallback", ""] :
                [button, mapped, shared, i % 2 == 0 ? "white" : "blue", "key", "fallback", ""];
            Sprite? Get(string part, bool rotate = false, bool colors = false)
            {
                string element = elements.GetValueOrDefault(part, part);
                foreach (string prefix in prefixes.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var image = Find($"{prefix} {element}");
                    if (image == null) continue;
                    float degrees = 0;
                    if (rotate && !prefix.Equals(button, StringComparison.OrdinalIgnoreCase)
                        && rotateParts.GetValueOrDefault(part) != "false"
                        && !float.TryParse(rotation.GetValueOrDefault(button), CultureInfo.InvariantCulture, out degrees))
                        degrees = keys == 4 ? angles[i] : 0;
                    return image with { Rotation = degrees, BeatColors = colors };
                }
                return null;
            }
            var tap = Get("tap note", true, true);
            if (tap == null && Find("arrow") is { } arrow)
                tap = arrow with { Rotation = keys == 4 ? angles[i] : 0, BeatColors = true };
            var head = Get("hold head inactive", true, true) ?? Get("hold head", true, true) ?? tap;
            var body = Get("hold body inactive") ?? Get("hold body") ?? Get("hold body active");
            var tail = Get("hold tail inactive") ?? Get("hold bottomcap inactive") ?? Get("hold tail")
                ?? Get("hold bottomcap active");
            var key = Get("go receptor", true) ?? Get("receptor", true) ?? Get("go receptor go", true)
                ?? Get("ready receptor", true);
            lanes[i] = new(46, 0, 0x111a33ff, tap, head, body, tail, key, Get("pressed receptor", true) ?? key,
                1, Get("hold body active"), Get("hold head active", true, true) ?? Get("hold active", true, true),
                Get("hold tail active") ?? Get("hold bottomcap active"), Get("tap explosion bright", true)
                ?? Get("tap explosion dim", true) ?? Get("tap explosion", true), Get("hold explosion", true));
        }
        if (lanes.Any(l => l.Tap != null))
            modes.Add(new(lanes, 406, JudgementLine: false, Centered: true,
                BodyStart: display.Number("StartDrawingHoldBodyOffsetFromHead", 0, -128, 128) / 64,
                BodyStop: display.Number("StopDrawingHoldBodyOffsetFromTail", 0, -128, 128) / 64,
                Top: Art("screengameplay lane cover", "lane cover", "lanecover", "lane cover top"),
                Bottom: Art("lane cover bottom"), Menus: Menus()));
    }
}
