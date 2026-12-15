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
    private string root = "";
    private readonly string name;

    static SkinSource() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public SkinSource(string path, CancellationToken token)
    {
        this.token = token;
        bool directory = Directory.Exists(path);
        name = directory ? new DirectoryInfo(path).Name : Path.GetFileNameWithoutExtension(path);
        int count = 0;
        void Add(string key, Func<Stream> read)
        {
            token.ThrowIfCancellationRequested();
            if (++count > 20000) throw new InvalidDataException("皮肤文件过多，请选择单个皮肤目录。");
            key = key.Replace('\\', '/');
            if (key.EndsWith('/')) return;
            if (key.Length > 768 || key.Contains(':') || key.Split('/').Any(s => s is "" or ".." or "."))
                throw new InvalidDataException("皮肤包包含无效路径。");
            if (!key.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
                files.TryAdd(key, read);
        }
        if (directory)
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 12,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var file in Directory.EnumerateFiles(path, "*", options))
                Add(Path.GetRelativePath(path, file), () => File.OpenRead(file));
        }
        else
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not (".zip" or ".osk" or ".smzip"))
                throw new InvalidDataException("请选择 .osk、.zip、.smzip 或皮肤文件夹。");
            if (new FileInfo(path).Length > 512L << 20) throw new InvalidDataException("皮肤包超过 512 MiB。");
            zip = ZipFile.OpenRead(path);
            try
            {
                foreach (var entry in zip.Entries) Add(entry.FullName, entry.Open);
            }
            catch { zip.Dispose(); throw; }
        }
    }

    public SkinDefinition Read(bool preferStandard = false)
    {
        static string Dir(string key) => key[..(key.LastIndexOf('/') + 1)];
        var roots = files.Keys.Where(k => !IsTheme(k)).Where(k => Path.GetFileName(k).ToLowerInvariant() is
            "skin.ini" or "metrics.ini" or "noteskin.lua").Select(Dir).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(d => d.Length).ToArray();
        if (roots.Length > 0)
        {
            root = roots[0];
            if (roots.Any(d => !d.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("包含多套皮肤，请分别选择单个皮肤的文件夹。");
        }
        else
        {
            string? file = files.Keys.OrderBy(k => k.Length).FirstOrDefault(k =>
                Path.GetFileName(k).StartsWith("mania-note", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(k).Contains("Tap Note", StringComparison.OrdinalIgnoreCase));
            if (file == null) throw new InvalidDataException("未找到 osu!mania 或 Etterna 音符资源。");
            root = Dir(file);
        }
        var label = root.Length == 0 ? name : Path.GetFileName(root.TrimEnd('/'));
        bool osu = Has("skin.ini") || Names.Any(n => n.StartsWith("mania-note", StringComparison.OrdinalIgnoreCase));
        var definition = osu ? ManiaSkin.Read(this, label, preferStandard) : EtternaSkin.Read(this, label);
        if (definition.Modes.Length == 0)
            throw new InvalidDataException("没有可用的 4K / 7K 音符贴图，请检查模式和资源路径。");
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
