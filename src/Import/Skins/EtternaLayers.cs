using System.Text.RegularExpressions;

namespace YokkoNeko.Import.Skins;

// Resolve only sibling NoteSkins already present in the selected index.
internal sealed class EtternaLayers
{
    public IniSection Display { get; } = new("notedisplay");
    public IniSection Global { get; } = new("global");
    public List<string> Scripts { get; } = [];
    public Dictionary<string, string> Metrics { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Files { get; } = [];
    public string Game { get; }

    private static string Parent(string path) => path[..(path.TrimEnd('/').LastIndexOf('/') + 1)];
    public EtternaLayers(SkinSource source)
    {
        string root = source.Root, folder = Parent(root);
        Game = Path.GetFileName(folder.TrimEnd('/')).ToLowerInvariant();
        if (Game.Length == 0) Game = source.GameFolder;
        var roots = source.Roots.ToHashSet(StringComparer.OrdinalIgnoreCase);
        roots.Add(Parent(folder) + "common/common/");
        // Allow texture subfolders but stop at the nearest independent skin.
        string Owner(string path)
        {
            string dir = path[..(path.LastIndexOf('/') + 1)];
            while (dir.Length > 0 && !roots.Contains(dir)) dir = Parent(dir);
            return dir;
        }
        var paths = source.IndexedNames.Where(p => !SkinSource.IsTheme(p)).ToLookup(Owner, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int depth = 0; depth < 12 && seen.Add(root); depth++)
        {
            var metrics = IniSection.Parse(source.IndexedText(root + "metrics.ini"));
            var global = metrics.FirstOrDefault(s => s.Name == "global");
            if (depth == 0 && global != null) Global = global;
            foreach (var section in metrics)
                foreach (var pair in section) Metrics.TryAdd(section.Name + "." + pair.Key, pair.Value);
            foreach (var section in metrics.Where(s => s.Name == "notedisplay"))
                foreach (var pair in section) Display.TryAdd(pair.Key, pair.Value);
            string script = source.IndexedText(root + "NoteSkin.lua");
            if (script.Length > 0) Scripts.Add(StripComments(script));
            Files.AddRange(paths[root].OrderBy(p => p.Count(c => c == '/')).ThenBy(p => p.Length)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase));
            if (root.Length == 0 || root.EndsWith("common/common/", StringComparison.OrdinalIgnoreCase)) break;
            string next = global?.GetValueOrDefault("FallbackNoteSkin")?.Trim('"') ??
                (root.Equals(folder + "default/", StringComparison.OrdinalIgnoreCase) ? "common" : "default");
            if (next is "" or "." or ".." || next.IndexOfAny(['/', '\\', ':']) >= 0) break;
            root = next.Equals("common", StringComparison.OrdinalIgnoreCase)
                ? Parent(folder) + "common/common/" : folder + next + "/";
            if (!paths.Contains(root)) break;
        }
    }

    public static string StripComments(string lua) =>
        Regex.Replace(lua, @"--\[\[.*?\]\]|--[^\r\n]*", "", RegexOptions.Singleline | RegexOptions.NonBacktracking);
}
