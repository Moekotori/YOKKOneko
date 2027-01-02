using YokkoNeko.Core;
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
    private SkinConfiguration[] Options { get; }
    public string[] Configurations => Options.Select(c => c.Key).ToArray();
    public (string Id, string Label)[] Choices(string prefix) => Options.Length <= 1 ? [] :
        Options.Select(c => (prefix + c.Key, c.Label)).ToArray();
    private SkinConfiguration Option(string key) =>
        Options.FirstOrDefault(c => c.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidDataException("issue.skin.preset");

    static SkinSource() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    // A library may provide logical filenames backed by a content-addressed file store.
    // Consume its index on the calling thread and retain no database objects.
    public SkinSource(string name, IEnumerable<(string Key, string File)> entries, CancellationToken token)
    {
        this.name = name;
        this.token = token;
        foreach (var (key, file) in entries)
            Add(key, () => File.OpenRead(file));
        Options = SkinConfiguration.Find(files.Keys, IsPlaySkin);
    }

    // Projected packages use the same index, asset limits and configuration parser as disk imports.
    public SkinSource(string name, IReadOnlyDictionary<string, byte[]> entries, CancellationToken token)
    {
        this.name = name;
        this.token = token;
        foreach (var (key, bytes) in entries)
            Add(key, () => new MemoryStream(bytes, writable: false));
        Options = SkinConfiguration.Find(files.Keys, IsPlaySkin);
    }

    private void Add(string key, Func<Stream> read)
    {
        token.ThrowIfCancellationRequested();
        if (++indexed > 20000) throw new InvalidDataException("issue.skin.files");
        key = key.Replace('\\', '/');
        if (key.EndsWith('/')) return;
        if (key.Length > 768 || key.Contains(':') || key.Split('/').Any(s => s is "" or ".." or "."))
            throw new InvalidDataException("issue.skin.path");
        if (!key.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
            files.TryAdd(key, read);
    }

    public SkinSource(string path, CancellationToken token)
    {
        this.token = token;
        string? direct = File.Exists(path) && BmsSkinFiles.Candidate(path) ? Path.GetFileName(path) : null;
        if (direct != null || File.Exists(path) && IsConfiguration(Path.GetFileName(path)))
            path = Path.GetDirectoryName(Path.GetFullPath(path))!;
        bool directory = Directory.Exists(path);
        name = directory ? new DirectoryInfo(path).Name : Path.GetFileNameWithoutExtension(path);
        if (directory)
        {
            Container = new DirectoryInfo(path).Parent?.Name.ToLowerInvariant() ?? "";
            var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 12,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var file in Directory.EnumerateFiles(path, "*", options))
                Add(Path.GetRelativePath(path, file), () => File.OpenRead(file));
        }
        else
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".zip" or ".osk" or ".smzip" or ".qs" or ".msz" or ".msp"))
                throw new InvalidDataException("issue.skin.format");
            long maxSize = extension == ".zip" ? 1024 : 512;
            if (new FileInfo(path).Length > maxSize << 20) throw new InvalidDataException(Issue.With("issue.skin.size", $"{maxSize}"));
            zip = ZipFile.OpenRead(path);
            try
            {
                // Windows archives can have unflagged GBK names. Keep valid UTF-8 untouched.
                if (zip.Entries.Any(e => e.FullName.Contains('\ufffd')))
                {
                    bool lr2 = zip.Entries.Any(e => e.Name.EndsWith(".lr2skin", StringComparison.OrdinalIgnoreCase));
                    zip.Dispose();
                    zip = ZipFile.Open(path, ZipArchiveMode.Read, Encoding.GetEncoding(lr2 ? 932 : 936));
                }
                foreach (var entry in zip.Entries) Add(entry.FullName, entry.Open);
            }
            catch { zip.Dispose(); throw; }
        }
        try
        {
            Options = SkinConfiguration.Find(files.Keys, key => (direct == null || key.Equals(direct,
                StringComparison.OrdinalIgnoreCase)) && IsPlaySkin(key));
            if (direct != null)
                Options = Options.Where(c => c.Key.Equals(direct, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        catch { zip?.Dispose(); throw; }
    }

    private int probeBudget = 8 << 20;
    private bool IsPlaySkin(string key)
    {
        if (probeBudget <= 0) return false;
        using var stream = files[key]();
        return BmsSkinFiles.Probe(stream, key, ref probeBudget);
    }

    public static bool IsMalodyConfiguration(string name) =>
        name.ToLowerInvariant() is "script-key-4k.mui" or "script-key-7k.mui" or "info.asm";
    public static bool IsConfiguration(string name) => IsMalodyConfiguration(name) ||
        name.ToLowerInvariant() is "skin.ini" or "skin.yml" or "metrics.ini" or "noteskin.lua"
        || name.EndsWith(".lr2skin", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".jsonskin", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".luaskin", StringComparison.OrdinalIgnoreCase);
    public static bool IsPlayJson(string path, Func<Stream> open, ref int budget) =>
        BmsSkinFiles.IsPlayJson(path, open, ref budget);
    public static bool IsNoteAsset(string name) => name.StartsWith("mania-note", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("note-hitobject-", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Tap Note", StringComparison.OrdinalIgnoreCase);

    public SkinDefinition Read(bool preferStandard = false, string? configuration = null)
    {
        if (Options.Length == 0) throw new InvalidDataException("issue.skin.missing");
        if (configuration == null && Options.Length > 1)
            throw new InvalidDataException("issue.skin.choice");
        var choice = configuration == null ? Options[0] : Option(configuration);
        root = choice.Root;
        string ini = choice.Key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)
            ? choice.Key[root.Length..] : "skin.ini";
        var label = root.Length == 0 ? name : Path.GetFileName(root.TrimEnd('/'));
        SkinDefinition definition;
        if (choice.Kind == SkinKind.LR2) return Lr2PlaySkin.Read(this, choice.Key);
        if (choice.Kind == SkinKind.Beatoraja) return BeatorajaPlaySkin.Read(this, choice.Key, token);
        if (choice.Kind == SkinKind.Etterna) definition = EtternaSkin.Read(this, label);
        else
        {
            string text = Text(ini);
            var sections = IniSection.Parse(text);
            bool quaver = !sections.Any(s => s.Name == "mania") && (choice.Kind == SkinKind.Quaver ||
                sections.Any(s => s.Name is "4k" or "7k" or "sharedk"));
            definition = quaver ? QuaverSkin.Read(this, label, sections) :
                ManiaSkin.Read(this, label, preferStandard, ini, text, sections);
        }
        if (definition.Modes.Length == 0)
            throw new InvalidDataException("issue.skin.notes");
        string preset = choice.Key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ? choice.Preset : "";
        if (preset.Length > 0) definition = definition with { Name = $"{definition.Name} · {preset}" };
        if (definition.Format == "osu!mania") definition = definition with
        {
            ImageNames = assets.Select(key => key.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && key.Length - root.Length <= 1024 ? key[root.Length..] : "").ToArray()
        };
        return definition;
    }

    internal IEnumerable<string> Names => files.Keys
        .Where(k => k.StartsWith(root, StringComparison.OrdinalIgnoreCase)).Select(k => k[root.Length..]);
    internal bool Has(string key) => files.ContainsKey(root + key);
    internal static bool IsTheme(string path) =>
        path.StartsWith("Themes/", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("/Themes/", StringComparison.OrdinalIgnoreCase);

    // A bundled theme can supply static interface art but never Lua or files outside this index.
    internal IEnumerable<string> ThemeNames => files.Keys.Where(IsTheme);
    internal int ThemeAsset(string key) => IsTheme(key) && files.ContainsKey(key)
        ? Index(key) : throw new InvalidDataException("issue.skin.asset");
    internal int Asset(string key) => Index(root + key);
    private int Index(string key)
    {
        if (ids.TryGetValue(key, out int id)) return id;
        if (assets.Count >= 2048) throw new InvalidDataException("issue.skin.count");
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
            if (result.Length + read > limit) throw new InvalidDataException("issue.skin.resource_size");
            result.Write(buffer[..read]);
        }
        return result.ToArray();
    }

    public const int MaxImageBytes = 64 << 20;
    public byte[] ImageBytes(int index) => Bytes(assets[index], MaxImageBytes);
    public byte[]? SoundBytes(string name) => Has(name) ? Bytes(root + name, 4 << 20) : null;

    internal string Root => root;
    internal IEnumerable<string> Roots => Options.Select(c => c.Root);
    private string Container { get; } = "";
    internal string GameFolder => root.Length == 0 ? Container : name.ToLowerInvariant();
    public IEnumerable<string> IndexedNames => files.Keys;
    public byte[] ReadEntry(string key, int limit) => Bytes(key, Math.Clamp(limit, 0, MaxImageBytes));
    internal int IndexedAsset(string path) => files.ContainsKey(path) ? Index(path) : throw new InvalidDataException("issue.skin.required");
    internal string Text(string key) => IndexedText(root + key);

    internal string IndexedText(string key, int fallback = 936)
    {
        if (!files.ContainsKey(key)) return "";
        byte[] bytes = Bytes(key, Math.Min(1 << 20, textBudget));
        textBudget -= bytes.Length;
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(fallback).GetString(bytes); }
    }

    public void Dispose() => zip?.Dispose();
}
