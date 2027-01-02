using System.Globalization;
using System.Text.RegularExpressions;

namespace YokkoNeko.Library;

// The mounted path is always the leading RAR, the .001 file or the final
// ZIP directory. All members retain that same identity across selection and play.
internal sealed record ArchiveVolumes(string Name, string[] Paths, long Revision)
{
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Numbered = new(@"^(.*\.(?:7z|zip|rar|osz|mcz|smzip|qp))\.(\d{3,5})$", Flags);
    private static readonly Regex Part = new(@"^(.*\.part)(\d{1,5})(\.rar)$", Flags);
    private static readonly Regex Legacy = new(@"^(.*)\.([rz])(\d{2,4})$", Flags);
    private static readonly StringComparison Comparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string Primary(string path)
    {
        var name = Path.GetFileName(path);
        var m = Numbered.Match(name);
        string leading;
        if (m.Success) leading = m.Groups[1].Value + "." + "1".PadLeft(m.Groups[2].Length, '0');
        else if ((m = Part.Match(name)).Success)
        {
            // part10 may belong to a part1 or part01 series.
            for (int width = m.Groups[2].Length; width >= 1; width--)
            {
                leading = m.Groups[1].Value + "1".PadLeft(width, '0') + m.Groups[3].Value;
                string candidate = Path.Combine(Path.GetDirectoryName(path) ?? "", leading);
                if (File.Exists(candidate) || width == 1 || m.Groups[2].Value[0] == '0') return candidate;
            }
            return path;
        }
        else if ((m = Legacy.Match(name)).Success)
        {
            string ext = m.Groups[2].Value.Equals("r", StringComparison.OrdinalIgnoreCase) ? ".rar" : ".zip";
            leading = m.Groups[1].Value + (char.IsUpper(m.Groups[2].Value[0]) ? ext.ToUpperInvariant() : ext);
        }
        else return path;
        return Path.Combine(Path.GetDirectoryName(path) ?? "", leading);
    }

    public static bool IsNumbered(string path) => Numbered.IsMatch(Path.GetFileName(path));
    public static string LogicalName(string path) => IsNumbered(path) ? Path.GetFileNameWithoutExtension(path) : path;
    public static bool HasParts(string path) => IsNumbered(path) || Part.IsMatch(Path.GetFileName(path)) ||
        path.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.ChangeExtension(path, ".r00")) ||
        path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.ChangeExtension(path, ".z01"));

    public static string WatchFilter(string path)
    {
        string name = Path.GetFileName(path);
        if (IsNumbered(name)) return Path.GetFileNameWithoutExtension(name) + ".*";
        var part = Part.Match(name);
        if (part.Success) return part.Groups[1].Value + "*" + part.Groups[3].Value;
        return HasParts(path) ? Path.GetFileNameWithoutExtension(name) + ".*" : name;
    }

    public static ArchiveVolumes Resolve(string path)
    {
        var name = Path.GetFileName(path);
        var n = Numbered.Match(name);
        var p = Part.Match(name);
        bool rar = name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase);
        bool legacy = !n.Success && !p.Success;
        if (legacy && !HasParts(path)) return new(name, [path], 0);
        string prefix = n.Success ? n.Groups[1].Value + "." : p.Success ? p.Groups[1].Value :
            Path.GetFileNameWithoutExtension(name) + (rar ? ".r" : ".z");
        string suffix = p.Success ? p.Groups[3].Value : "";
        int width = n.Success ? n.Groups[2].Length : p.Success ? p.Groups[2].Length : 2;
        int start = legacy && rar ? 0 : 1;
        var parts = new SortedDictionary<int, string>();
        foreach (var item in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*",
            new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false }))
        {
            string file = Path.GetFileName(item);
            if (!file.StartsWith(prefix, Comparison) || !file.EndsWith(suffix, Comparison)) continue;
            int length = file.Length - prefix.Length - suffix.Length;
            if (length < width || length > 5 ||
                !int.TryParse(file.AsSpan(prefix.Length, length), NumberStyles.None, CultureInfo.InvariantCulture, out int i) ||
                i < start || i.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0').Length != length) continue;
            if (parts.Count >= 4096 || !parts.TryAdd(i, item)) throw new InvalidDataException("issue.archive.entries");
        }
        if (parts.Count == 0 || parts.Keys.Last() - start + 1 != parts.Count)
            throw new InvalidDataException("issue.archive.volume");
        string[] paths = !legacy ? parts.Values.ToArray() :
            rar ? [path, .. parts.Values] : [.. parts.Values, path];
        long revision = 0;
        foreach (var file in paths)
        {
            var info = new FileInfo(file);
            revision = unchecked((revision * 397 + info.Length) * 397 + info.LastWriteTimeUtc.Ticks);
        }
        return new(LogicalName(name), paths, revision);
    }
}
