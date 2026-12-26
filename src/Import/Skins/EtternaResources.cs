using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Indexed resources and literal fallbacks for unsupported or invalid actors.
internal sealed class EtternaResources
{
    private static readonly Regex Grid = new(@"(?:^| )([0-9]{1,2})x([0-9]{1,2})(?: |$)", RegexOptions.IgnoreCase);
    private readonly SkinSource source;
    private readonly Dictionary<string, string> actors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> theme = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> redirects = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AtlasAnimation> animations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite?> resolved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> scripts = new(StringComparer.OrdinalIgnoreCase);
    private static string Normalize(string name) =>
        string.Join(" ", name.Trim().TrimStart('_').Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    public IEnumerable<string> Names => images.Keys.Concat(redirects.Keys).Concat(actors.Keys);

    public EtternaResources(SkinSource source, EtternaLayers layers)
    {
        this.source = source;
        foreach (string path in source.ThemeNames.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
            string stem = Normalize(Path.GetFileNameWithoutExtension(path)).Split('(')[0].Trim();
            if (stem == "default") stem = Normalize(Path.GetFileName(Path.GetDirectoryName(path)) ?? "");
            theme.TryAdd(stem, path);
        }
        foreach (var path in layers.Files)
        {
            string stem = Normalize(Path.GetFileNameWithoutExtension(path));
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".lua")
            {
                // Child art outranks a parent's actor/redirect with the same element name.
                if (!images.ContainsKey(stem) && !redirects.ContainsKey(stem)) actors.TryAdd(stem, path);
                continue;
            }
            if (ext is ".redir" or ".sprite")
            {
                if (images.ContainsKey(stem) || actors.ContainsKey(stem) || redirects.ContainsKey(stem)) continue;
                var text = source.IndexedText(path);
                var info = ext == ".sprite" ? IniSection.Parse(text).FirstOrDefault(s => s.Value("Texture").Length > 0) : null;
                if (info != null && EtternaAnimation.Table(info) is { } animation) animations.TryAdd(stem, animation);
                var target = ext == ".sprite" ? info?.Value("Texture") : text.Split('\n')[0].Trim();
                if (!string.IsNullOrEmpty(target))
                {
                    string next = Normalize(Path.GetFileNameWithoutExtension(target.Trim('"')));
                    if (next != stem) redirects.Add(stem, next);
                }
                continue;
            }
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
            var grid = Grid.Match(stem);
            int cols = grid.Success ? Math.Clamp(int.Parse(grid.Groups[1].Value), 1, 64) : 1;
            int rows = grid.Success ? Math.Clamp(int.Parse(grid.Groups[2].Value), 1, 64) : 1;
            string key = Grid.Replace(stem, " ").Split('(')[0].Trim();
            var image = new Sprite([source.IndexedAsset(path)], Columns: cols, Rows: rows);
            images.TryAdd(key, image);
            images.TryAdd(stem, image);
        }
    }

    public Sprite? Art(params string[] names)
    {
        foreach (string name in names)
        {
            if (theme.TryGetValue(name, out var path)) return new([source.ThemeAsset(path)]);
            if (images.TryGetValue(name, out var local)) return local;
        }
        return null;
    }

    public SkinMenus Menus() => new(
        Art("screenselectmusic background", "screentitlemenu background", "menu-background"),
        Art("musicwheelitem song normalpart", "menu-button-background"), Art("menu-back"),
        Art("screenpause overlay", "screenpause background", "screengameplay pause", "pause-overlay"),
        Art("pause-continue"), Art("pause-retry"), Art("pause-back"),
        Art("screenevaluation background", "screenevaluationstage background", "ranking-panel"),
        Art("screenevaluation header", "ranking-title"), Art("ranking-retry"), null, null);

    public Sprite? Texture(string name) => images.GetValueOrDefault(Normalize(name).Split('(')[0].Trim());

    public string? Code(string name)
    {
        string key = Normalize(name);
        for (int i = 0; i < 12 && redirects.TryGetValue(key, out var next); i++) key = next;
        if (!actors.TryGetValue(key, out var actor)) return null;
        if (!scripts.TryGetValue(actor, out var sourceCode)) scripts[actor] = sourceCode = source.IndexedText(actor);
        return sourceCode;
    }

    public Sprite? Find(string name)
    {
        string key = Normalize(name);
        if (!resolved.TryGetValue(key, out var result)) resolved[key] = result = Resolve(key);
        return result;
    }

    private Sprite? Resolve(string key)
    {
        AtlasAnimation? animation = null;
        Sprite Use(Sprite value) => animation != null && animation.Cells.All(c => c < value.Columns * value.Rows)
            ? value with { Animation = animation } : value;
        for (int i = 0; i < 12; i++)
        {
            animation ??= animations.GetValueOrDefault(key);
            if (redirects.TryGetValue(key, out var next)) { key = next; continue; }
            if (images.TryGetValue(key, out var sprite) && !actors.ContainsKey(key)) return Use(sprite);
            // Common actor files refer to a separate texture, e.g. "_arrow 1x8".
            if (Code(key) is not { } text) break;
            string code = EtternaLayers.StripComments(text);
            animation ??= EtternaAnimation.Actor(code);
            foreach (Match m in Regex.Matches(code, """GetPath\s*\(\s*['"]([^'"\r\n]*)['"]\s*,\s*['"]([^'"\r\n]*)['"]""",
                         RegexOptions.NonBacktracking | RegexOptions.IgnoreCase))
            {
                string target = Normalize(m.Groups[1].Value + " " + m.Groups[2].Value);
                if (images.TryGetValue(target, out var named) || images.TryGetValue(target + " go", out named))
                    return Use(named);
            }
            foreach (Match m in Regex.Matches(code, """['"]([^'"\r\n]+)['"]""", RegexOptions.NonBacktracking))
                if (images.TryGetValue(Normalize(Path.GetFileNameWithoutExtension(m.Groups[1].Value)), out var texture))
                    return Use(texture);
            if (sprite != null) return Use(sprite);
            break;
        }
        return null;
    }
}
