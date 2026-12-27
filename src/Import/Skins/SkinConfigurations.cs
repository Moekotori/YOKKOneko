namespace YokkoNeko.Import.Skins;

internal enum SkinKind { Mania, Quaver, Etterna, LR2, Beatoraja }

// Each choice points to an actual indexed entry. Several markers in one NoteSkin
// are one choice, whereas osu! replacement INIs are separate choices.
internal sealed record SkinConfiguration(string Key, string Root, SkinKind Kind)
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    private static string Dir(string key) => key[..(key.LastIndexOf('/') + 1)];
    private static bool Main(string key) => Paths.Equals(Path.GetFileName(key), "skin.ini");
    public string Preset => Kind == SkinKind.Mania ? IniLabel(Key[Root.Length..]) : "";
    private static string IniLabel(string key) => Main(key) ? Dir(key).TrimEnd('/') : key;
    public string Label => Kind == SkinKind.Mania ? IniLabel(Key) :
        $"[{Kind}]  {(Root.Length > 0 && (Main(Key) || Kind == SkinKind.Etterna || QuaverArt.Root(Key) != null) ? Root.TrimEnd('/') : Key)}";

    private static bool SupportedNoteSkin(string dir)
    {
        var parts = dir.TrimEnd('/').Split('/');
        if (parts.Length < 2) return true;
        string game = parts[^2].ToLowerInvariant();
        if (game is "dance" or "kb7" or "beat") return true;
        return game is not ("common" or "pump" or "kb6" or "popn" or "para" or "techno" or "lights" or "kickbox")
            && !(parts.Length >= 3 && Paths.Equals(parts[^3], "NoteSkins"));
    }

    internal static SkinConfiguration[] Find(IEnumerable<string> entries, Func<string, bool> playSkin)
    {
        var names = entries.Where(k => !SkinSource.IsTheme(k)).ToHashSet(Paths);
        var roots = new Dictionary<string, (string Key, SkinKind Kind)>(Paths);
        var quaver = new HashSet<string>(Paths);
        foreach (string path in names.OrderBy(k => k, Paths))
        {
            string file = Path.GetFileName(path), dir = Dir(path);
            if (Paths.Equals(file, "skin.yml"))
            {
                quaver.Add(dir);
                if (!names.Contains(dir + "skin.ini")) roots[dir] = (path, SkinKind.Quaver);
            }
            else if (QuaverArt.Root(path) is { } folder)
            {
                quaver.Add(folder);
                roots.TryAdd(folder, (path, SkinKind.Quaver));
            }
            else if (Main(path))
                roots[dir] = (path, SkinKind.Mania);
            else if ((Paths.Equals(file, "metrics.ini") || Paths.Equals(file, "noteskin.lua")) &&
                !names.Contains(dir + "skin.ini"))
            {
                if (Paths.Equals(file, "metrics.ini") || !names.Contains(dir + "metrics.ini"))
                    roots[dir] = (path, SkinKind.Etterna);
            }
            else if (file.Contains("Tap Note", StringComparison.OrdinalIgnoreCase))
                roots.TryAdd(dir, (path, SkinKind.Etterna));
        }

        var result = new List<SkinConfiguration>();
        foreach (string key in names)
        {
            string dir = Dir(key);
            if (BmsSkinFiles.Candidate(key) && playSkin(key))
            {
                result.Add(new(key, dir, key.EndsWith(".lr2skin", StringComparison.OrdinalIgnoreCase)
                    ? SkinKind.LR2 : SkinKind.Beatoraja));
                continue;
            }
            if (!roots.TryGetValue(dir, out var marker) || !Main(marker.Key)) continue;
            string stem = Path.GetFileNameWithoutExtension(key).ToLowerInvariant();
            if (!key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ||
                !(stem.StartsWith("skin", StringComparison.Ordinal) || stem is "4k" or "7k")) continue;
            bool isQuaver = quaver.Contains(dir);
            // Nested osu! presets can borrow art from their parent, never from a sibling.
            string root = dir;
            if (!isQuaver)
                for (int i = 0; i < dir.Length; i++)
                    if ((i == 0 || dir[i - 1] == '/') && names.Contains(dir[..i] + "skin.ini") &&
                        !quaver.Contains(dir[..i])) { root = dir[..i]; break; }
            result.Add(new(key, root, isQuaver ? SkinKind.Quaver : SkinKind.Mania));
        }
        foreach (var (dir, marker) in roots)
            if (!Main(marker.Key) && (marker.Kind != SkinKind.Etterna || SupportedNoteSkin(dir)))
                result.Add(new(marker.Key, dir, marker.Kind));
        if (result.Count == 0 && names.OrderBy(k => k.Length).FirstOrDefault(k =>
                Path.GetFileName(k).StartsWith("mania-note", StringComparison.OrdinalIgnoreCase)) is { } note)
            result.Add(new(note, Dir(note), SkinKind.Mania));
        return result.OrderBy(c => c.Key.Count(ch => ch == '/')).ThenBy(c => Dir(c.Key), Paths)
            .ThenByDescending(c => Main(c.Key)).ThenBy(c => c.Key, Paths).ToArray();
    }
}
