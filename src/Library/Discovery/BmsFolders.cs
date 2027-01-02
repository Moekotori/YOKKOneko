using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Discovery;

internal static class BmsFolders
{
    internal static void Probe(string root, Action<string, string> add,
        Func<string, CancellationToken, IEnumerable<string>>? database, CancellationToken token)
    {
        var lr2 = Path.Combine(root, "LR2files");
        if (Directory.Exists(lr2) || File.Exists(Path.Combine(root, "LR2body.exe")))
        {
            var paths = new HashSet<string>(LibrarySources.Paths);
            foreach (var file in new[] { Path.Combine(lr2, "Config", "config.xml"), Path.Combine(root, "config.xml") })
                Read(file, ReadLr2, paths);
            Append("LR2", paths, Path.Combine(lr2, "Database", "song.db"), Path.Combine(lr2, "BMS"));
        }

        var json = Path.Combine(root, "config_sys.json");
        var older = Path.Combine(root, "config.json");
        var songs = Path.Combine(root, "songdata.db");
        if (File.Exists(json) || File.Exists(older) || File.Exists(songs))
        {
            var paths = new HashSet<string>(LibrarySources.Paths);
            Read(json, ReadRaja, paths);
            if (paths.Count == 0) Read(older, ReadRaja, paths);
            Append("beatoraja", paths, songs, Path.Combine(root, "BMS"));
        }

        void Read(string file, Func<byte[], IEnumerable<string>> parse, HashSet<string> paths)
        {
            try
            {
                if (new FileInfo(file) is not { Exists: true, Length: > 0 and <= 2097152 } info ||
                    (info.Attributes & (FileAttributes.Offline | FileAttributes.ReparsePoint)) != 0) return;
                foreach (var value in parse(File.ReadAllBytes(file)).Take(256))
                    if (Resolve(root, value) is { } folder && Directory.Exists(folder)) paths.Add(folder);
            }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is XmlException or JsonException) { }
        }

        void Append(string name, HashSet<string> paths, string file, string fallback)
        {
            token.ThrowIfCancellationRequested();
            if (paths.Count == 0 && database != null && File.Exists(file))
            {
                try
                {
                    foreach (var raw in database(file, token))
                        if (Resolve(root, raw) is { } path) paths.Add(path);
                }
                catch (Exception e) when (ScanBuilder.FileError(e) || e is DllNotFoundException or EntryPointNotFoundException) { }
            }
            if (paths.Count == 0 || !paths.Any(Directory.Exists))
            {
                paths.Add(fallback);
                paths.Add(Path.Combine(root, "BMS"));
                paths.Add(Path.Combine(root, "Songs"));
            }
            // Some databases list every nested pack and song. Mount just their outermost directories.
            int left = 128;
            foreach (var path in paths.OrderBy(p => p.Length))
            {
                token.ThrowIfCancellationRequested();
                if (Covered(path, paths) || !Directory.Exists(path)) continue;
                add(name, path);
                if (--left == 0) break;
            }
        }
    }

    private static bool Covered(string path, HashSet<string> paths)
    {
        while (Path.GetDirectoryName(path) is { } parent)
        {
            if (paths.Contains(parent)) return true;
            path = parent;
        }
        return false;
    }

    private static string? Resolve(string root, string raw)
    {
        var value = raw.Trim().Trim('"').Replace('\\', Path.DirectorySeparatorChar);
        if (value.Length is 0 or > 2048 || value.StartsWith(@"\\") || value.StartsWith("//") ||
            value.EndsWith(".lr2folder", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value, root));
            if (Path.GetDirectoryName(path) == null || path.StartsWith(@"\\") ||
                LibrarySources.Paths.Equals(root, path) ||
                root.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;
            string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (relative.ToLowerInvariant().Split('/') is ["lr2files", "theme" or "customfolder" or "database"
                or "config" or "sound" or "bgm", ..] or ["lr2files"]) return null;
            return path;
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return null; }
    }

    private static IEnumerable<string> ReadRaja(byte[] bytes)
    {
        using var json = JsonDocument.Parse(new MemoryStream(bytes), new() { AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip });
        if (json.RootElement.ValueKind != JsonValueKind.Object) yield break;
        foreach (var field in json.RootElement.EnumerateObject())
            if (field.Name.Equals("bmsroot", StringComparison.OrdinalIgnoreCase) && field.Value.ValueKind == JsonValueKind.Array)
                foreach (var item in field.Value.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.String) yield return item.GetString()!;
    }

    private static IEnumerable<string> ReadLr2(byte[] bytes)
    {
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { text = CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetString(bytes); }
        using var reader = XmlReader.Create(new StringReader(text.TrimStart('\uFEFF')),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var doc = XDocument.Load(reader);
        foreach (var node in doc.Descendants())
        {
            var key = node.Name.LocalName.ToLowerInvariant();
            if (!(key.StartsWith("bms") || key.StartsWith("song") || key.StartsWith("root") ||
                key is "folder" or "path" or "directory" or "dir")) continue;
            if (!node.HasElements) yield return node.Value;
            foreach (var attr in node.Attributes())
                if (attr.Name.LocalName.ToLowerInvariant() is "path" or "folder" or "dir" or "value")
                    yield return attr.Value;
        }
    }
}
