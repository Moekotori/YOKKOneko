using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Never extract archive paths. Metadata and redirects can only reference indexed, local entries.
public sealed class SkinSource : IDisposable
{
    private readonly Dictionary<string, Func<Stream>> files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> ids = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> assets = [];
    private readonly CancellationToken token;
    private readonly ZipArchive? zip;
    private int textBudget = 4 << 20;
    private int indexed;
    private string root = "";
    private readonly string name;
    public string[] Configurations { get; }

    static SkinSource() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    // A library may provide logical filenames backed by a content-addressed file store.
    // Consume its index on the calling thread and retain no database objects.
    public SkinSource(string name, IEnumerable<(string Key, string File)> entries, CancellationToken token)
    {
        this.name = name;
        this.token = token;
        foreach (var (key, file) in entries)
            Add(key, () => File.OpenRead(file));
        Configurations = FindConfigurations();
    }

    private void Add(string key, Func<Stream> read)
    {
        token.ThrowIfCancellationRequested();
        if (++indexed > 20000) throw new InvalidDataException("皮肤文件过多，请选择单个皮肤目录。");
        key = key.Replace('\\', '/');
        if (key.EndsWith('/')) return;
        if (key.Length > 768 || key.Contains(':') || key.Split('/').Any(s => s is "" or ".." or "."))
            throw new InvalidDataException("皮肤包包含无效路径。");
        if (!key.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
            files.TryAdd(key, read);
    }

    public SkinSource(string path, CancellationToken token)
    {
        this.token = token;
        bool directory = Directory.Exists(path);
        name = directory ? new DirectoryInfo(path).Name : Path.GetFileNameWithoutExtension(path);
        if (directory)
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 12,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var file in Directory.EnumerateFiles(path, "*", options))
                Add(Path.GetRelativePath(path, file), () => File.OpenRead(file));
        }
        else
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".zip" or ".osk" or ".smzip"))
                throw new InvalidDataException("请选择 .osk、.zip、.smzip 或皮肤文件夹。");
            long maxSize = extension == ".zip" ? 1024 : 512;
            if (new FileInfo(path).Length > maxSize << 20) throw new InvalidDataException($"皮肤包超过 {maxSize} MiB。");
            zip = ZipFile.OpenRead(path);
            try
            {
                // Windows archives can have unflagged GBK names. Keep valid UTF-8 untouched.
                if (zip.Entries.Any(e => e.FullName.Contains('\ufffd')))
                {
                    zip.Dispose();
                    zip = ZipFile.Open(path, ZipArchiveMode.Read, Encoding.GetEncoding(936));
                }
                foreach (var entry in zip.Entries) Add(entry.FullName, entry.Open);
            }
            catch { zip.Dispose(); throw; }
        }
        Configurations = FindConfigurations();
    }

    private static string Dir(string key) => key[..(key.LastIndexOf('/') + 1)];
    private static bool Main(string key) => Path.GetFileName(key).Equals("skin.ini", StringComparison.OrdinalIgnoreCase);
    public static string ConfigurationLabel(string key) => Main(key) ? Dir(key).TrimEnd('/') : key;

    private string[] FindConfigurations()
    {
        bool Configuration(string key)
        {
            if (!key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) || IsTheme(key)) return false;
            if (Main(key)) return true;
            // Optional replacement INIs are meaningful next to a skin. Ignore unrelated
            // files such as credits.ini, desktop.ini and Etterna's metrics.ini.
            string name = Path.GetFileNameWithoutExtension(key);
            return (name.StartsWith("skin", StringComparison.OrdinalIgnoreCase) || name.ToLowerInvariant() is "4k" or "7k")
                && files.ContainsKey(Dir(key) + "skin.ini");
        }
        return files.Keys.Where(Configuration).OrderBy(k => k.Count(c => c == '/'))
            .ThenBy(Dir, StringComparer.OrdinalIgnoreCase).ThenByDescending(Main)
            .ThenBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public SkinDefinition Read(bool preferStandard = false, string? configuration = null)
    {
        string ini = "skin.ini";
        if (configuration != null)
        {
            if (!Configurations.Contains(configuration, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("所选配置已不存在，请重新打开皮肤包。");
            // A nested preset is written to replace the top-level skin.ini in osu!.
            // Keep image and sample paths relative to that skin, isolated from its siblings.
            root = Configurations.Select(Dir).First(dir => configuration.StartsWith(dir, StringComparison.OrdinalIgnoreCase));
            ini = configuration[root.Length..];
        }
        else
        {
            var roots = files.Keys.Where(k => !IsTheme(k)).Where(k => Path.GetFileName(k).ToLowerInvariant() is
                "skin.ini" or "metrics.ini" or "noteskin.lua").Select(Dir).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(d => d.Length).ToArray();
            if (roots.Length > 0)
            {
                root = roots[0];
                if (roots.Any(d => !d.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("包含多套皮肤，请选择要导入的皮肤。");
            }
            else
            {
                string? file = files.Keys.OrderBy(k => k.Length).FirstOrDefault(k =>
                    Path.GetFileName(k).StartsWith("mania-note", StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileName(k).Contains("Tap Note", StringComparison.OrdinalIgnoreCase));
                if (file == null) throw new InvalidDataException("未找到 osu!mania 或 Etterna 音符资源。");
                root = Dir(file);
            }
        }
        var label = root.Length == 0 ? name : Path.GetFileName(root.TrimEnd('/'));
        bool osu = Has("skin.ini") || Names.Any(n => n.StartsWith("mania-note", StringComparison.OrdinalIgnoreCase));
        var definition = osu ? ManiaSkin.Read(this, label, preferStandard, ini) : EtternaSkin.Read(this, label);
        if (definition.Modes.Length == 0)
            throw new InvalidDataException("没有可用的 4K / 7K 音符贴图，请检查模式和资源路径。");
        string preset = ConfigurationLabel(ini);
        if (preset.Length > 0) definition = definition with { Name = $"{definition.Name} · {preset}" };
        if (osu) definition = definition with
        {
            ImageNames = assets.Select(key => key.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && key.Length - root.Length <= 1024 ? key[root.Length..] : "").ToArray()
        };
        return definition;
    }

    internal IEnumerable<string> Names => files.Keys
        .Where(k => k.StartsWith(root, StringComparison.OrdinalIgnoreCase)).Select(k => k[root.Length..]);
    internal bool Has(string key) => files.ContainsKey(root + key);
    private static bool IsTheme(string path) =>
        path.StartsWith("Themes/", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("/Themes/", StringComparison.OrdinalIgnoreCase);

    // A bundled theme can supply static interface art but never Lua or files outside this index.
    internal IEnumerable<string> ThemeNames => files.Keys.Where(IsTheme);
    internal int ThemeAsset(string key) => IsTheme(key) && files.ContainsKey(key)
        ? Index(key) : throw new InvalidDataException("无效的主题资源。");
    internal int Asset(string key) => Index(root + key);
    private int Index(string key)
    {
        if (ids.TryGetValue(key, out int id)) return id;
        if (assets.Count >= 2048) throw new InvalidDataException("皮肤引用的图片超过 2048 张。");
        ids.Add(key, assets.Count);
        assets.Add(key);
        return assets.Count - 1;
    }

    private byte[] Bytes(string key, int limit)
    {
        token.ThrowIfCancellationRequested();
        using var stream = files[key]();
        using var result = new MemoryStream();
        Span<byte> buffer = stackalloc byte[16384];
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            token.ThrowIfCancellationRequested();
            if (result.Length + read > limit) throw new InvalidDataException("皮肤资源超出大小限制。");
            result.Write(buffer[..read]);
        }
        return result.ToArray();
    }

    public const int MaxImageBytes = 64 << 20;
    public byte[] ImageBytes(int index) => Bytes(assets[index], MaxImageBytes);
    public byte[]? SoundBytes(string name) => Has(name) ? Bytes(root + name, 4 << 20) : null;

    internal string Text(string key)
    {
        if (!Has(key)) return "";
        byte[] bytes = Bytes(root + key, Math.Min(1 << 20, textBudget));
        textBudget -= bytes.Length;
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(936).GetString(bytes); }
    }

    public void Dispose() => zip?.Dispose();
}
