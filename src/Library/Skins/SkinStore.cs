using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Import.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

[JsonSerializable(typeof(SkinDefinition))]
[JsonSerializable(typeof(SkinSelection))]
internal partial class SkinJson : JsonSerializerContext;

public delegate (SkinSource? Source, (string Id, string Label)[] Choices) OpenSkinCatalog(
    string database, string? id, CancellationToken token);

public sealed class SkinStore(string folder, Func<byte[], bool, SkinPixels> decode, OpenSkinCatalog? openLazer = null) : ISkinStore
{
    private string Preferences => Path.Combine(folder, "selection.json");
    internal string Package(Guid id) => Path.Combine(folder, $"{id:N}.skin");
    private const long MaxPixels = 32L << 20;

    public SkinSelection Restore()
    {
        try
        {
            if (File.Exists(Preferences) && JsonSerializer.Deserialize(File.ReadAllBytes(Preferences),
                    SkinJson.Default.SkinSelection) is { Keys: 4 or 7, Cut: >= 0 and <= 2 } selection)
                return selection;
        }
        catch (JsonException) { }
        return new();
    }

    public void Save(SkinSelection selection)
    {
        Directory.CreateDirectory(folder);
        string temp = Preferences + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(selection, SkinJson.Default.SkinSelection));
        File.Move(temp, Preferences, true);
    }

    private static SkinInfo Info(Guid id, SkinDefinition d) =>
        new(id, d.Name, d.Author, d.Format, d.Modes.Select(m => m.Keys).ToArray());

    private static SkinDefinition ReadDefinition(ZipArchive zip)
    {
        if (zip.GetEntry("skin.json") is not { Length: <= 4194304 } entry)
            throw new InvalidDataException("皮肤索引损坏。");
        using var stream = entry.Open();
        try { return JsonSerializer.Deserialize(stream, SkinJson.Default.SkinDefinition)
            ?? throw new InvalidDataException("皮肤索引为空。"); }
        catch (JsonException ex) { throw new InvalidDataException("皮肤索引损坏。", ex); }
    }

    public SkinInfo[] List()
    {
        if (!Directory.Exists(folder)) return [];
        var items = new List<SkinInfo>();
        foreach (string path in Directory.EnumerateFiles(folder, "*.skin"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id)) continue;
            try
            {
                using var zip = ZipFile.OpenRead(path);
                items.Add(Info(id, ReadDefinition(zip)));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { }
        }
        return items.OrderBy(i => i.Name).ThenBy(i => i.Id).ToArray();
    }

    private static IEnumerable<int> Used(SkinMode mode) => mode.Lanes.SelectMany(lane => lane.Sprites())
        .Concat([mode.Hint, mode.Left, mode.Right, mode.Bottom, mode.Top, mode.StageLight])
        .Concat([mode.Stage?.Mask, mode.Stage?.TimingLine, mode.Stage?.TopCover, mode.Stage?.BottomCover])
        .Concat(mode.Ratings ?? []).Concat(mode.Hud?.Sprites() ?? [])
        .Concat(mode.Menus?.Round() ?? [])
        .Concat((mode.Covers ?? []).SelectMany(c => c.Idle.Concat(c.Pressed))).OfType<Sprite>()
        .SelectMany(sprite => sprite.Images()).Distinct();

    private static string CatalogPath(string directory)
    {
        if (!Directory.Exists(Path.Combine(directory, "files")) || File.Exists(Path.Combine(directory, "skin.ini")))
            return directory;
        string main = Path.Combine(directory, "client.realm");
        if (File.Exists(main)) return main;
        // Some clients only have a versioned database. Don't guess between several saves.
        string[] versions = Directory.EnumerateFiles(directory, "client_*.realm").Take(2).ToArray();
        return versions.Length switch
        {
            0 => directory,
            1 => versions[0],
            _ => throw new InvalidDataException("发现多个 lazer 数据库，请直接选择要读取的 .realm 文件。")
        };
    }

    public (SkinInfo? Installed, (string Id, string Label)[] Choices) Install(
        string path, string? configuration, CancellationToken token)
    {
        string prefix = "";
        SkinSource? selected = null;
        if (openLazer != null && Directory.Exists(path)) path = CatalogPath(path);
        if (path.EndsWith(".realm", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(path))
        {
            if (openLazer == null) throw new InvalidDataException("当前平台不支持读取 lazer 数据库。");
            var parts = configuration?.Split('/', 2);
            var catalog = openLazer(path, parts?[0], token);
            if (catalog.Source == null) return (null, catalog.Choices);
            selected = catalog.Source;
            prefix = parts?[0] + "/";
            configuration = parts is { Length: 2 } ? parts[1] : null;
        }
        using var source = selected ?? new SkinSource(path, token);
        if (configuration == null && source.Choices(prefix) is { Length: > 0 } choices)
            return (null, choices);
        var definition = source.Read(configuration: configuration);
        var item = TryInstall(source, definition, token);
        if (item == null && definition.Format == "osu!mania")
            item = TryInstall(source, source.Read(preferStandard: true, configuration: configuration), token);
        return (item ?? throw new InvalidDataException("单个键数的皮肤解码后超过 128 MiB。"), []);
    }

    private SkinInfo? TryInstall(SkinSource source, SkinDefinition definition, CancellationToken token)
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(folder);
        string temp = Package(id) + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                if (definition.Format is "osu!mania" or "Quaver") SkinSounds.Pack(source, zip, definition.Format);
                using (var metadata = zip.CreateEntry("skin.json").Open())
                {
                    JsonSerializer.Serialize(metadata, definition, SkinJson.Default.SkinDefinition);
                    if (metadata.Position > 4194304)
                        throw new InvalidDataException("皮肤模型或动画数据超过 4 MiB。");
                }
                long bytesLeft = 128 << 20;
                var sizes = new Dictionary<int, long>();
                foreach (var mode in definition.Modes)
                {
                    // Menu textures are loaded independently of the field. Budget each loaded set.
                    foreach (var set in new[] { Used(mode), MenuImages(mode) })
                    {
                        long pixels = 0;
                        foreach (int index in set)
                        {
                            token.ThrowIfCancellationRequested();
                            if (!sizes.TryGetValue(index, out var count))
                            {
                                byte[] data = source.ImageBytes(index);
                                if ((bytesLeft -= data.Length) < 0) throw new InvalidDataException("皮肤图片总计超过 128 MiB。");
                                count = SkinImageHeader.PixelCount(data);
                                sizes.Add(index, count);
                                using var output = zip.CreateEntry(index.ToString(), LegacyTiff.Matches(data)
                                    ? CompressionLevel.Fastest : CompressionLevel.NoCompression).Open();
                                output.Write(data);
                            }
                            if ((pixels += count) > MaxPixels) return null;
                        }
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, Package(id));
            return Info(id, definition);
        }
        finally { File.Delete(temp); }
    }

    private static IEnumerable<int> MenuImages(SkinMode mode) =>
        (mode.Menus?.Selection() ?? []).OfType<Sprite>().SelectMany(s => s.Frames).Distinct();

    public PreparedSkin? PrepareMenu(CancellationToken token)
    {
        var selection = Restore();
        return selection.Selected == Guid.Empty || selection.Layout.Plain ? null :
            Read(selection.Selected, selection.Keys, token, true);
    }

    public PreparedSkin Prepare(Guid id, int keys, CancellationToken token) => Read(id, keys, token, false);

    public IReadOnlyList<SkinInfo> BmsThemes { get; } = [Aerial.Info, GenericTheme.Info];
    public PreparedSkin PrepareBms(Guid id, BmsLayout layout, BmsHoldMode holds, CancellationToken token)
    {
        if (id == Aerial.Info.Id) return Aerial.Load(layout, holds, decode, token);
        if (id == GenericTheme.Info.Id) return GenericTheme.Load(layout, holds, decode, token);
        throw new InvalidDataException("未知的 BMS 皮肤。");
    }

    private PreparedSkin Read(Guid id, int keys, CancellationToken token, bool menu)
    {
        using var zip = ZipFile.OpenRead(Package(id));
        var definition = ReadDefinition(zip);
        var mode = definition.Modes.FirstOrDefault(m => m.Keys == keys)
            ?? throw new InvalidDataException($"此皮肤没有 {keys}K 配置。");
        var images = new Dictionary<int, SkinPixels>();
        var interfaceArt = mode.Menus?.Round().OfType<Sprite>().SelectMany(s => s.Frames).ToHashSet();
        long pixels = 0;
        foreach (int index in menu ? MenuImages(mode) : Used(mode))
        {
            token.ThrowIfCancellationRequested();
            if (zip.GetEntry(index.ToString()) is not { Length: <= SkinSource.MaxImageBytes } entry)
                throw new InvalidDataException("缺少皮肤图片。");
            byte[] data = new byte[entry.Length];
            using (var stream = entry.Open()) stream.ReadExactly(data);
            if ((pixels += SkinImageHeader.PixelCount(data)) > MaxPixels) throw new InvalidDataException("皮肤超过纹理预算。");
            bool singleTexture = menu || interfaceArt?.Contains(index) == true;
            images.Add(index, LegacyTiff.Matches(data) ? LegacyTiff.Read(data).Decode(data) : decode(data, singleTexture));
        }
        return new(mode, images)
        {
            ImageNames = definition.ImageNames, PackageId = id,
            CreateActorUpdate = !menu && mode.Scripts is { } scripts ? () => new LiveNoteSkin(scripts).Update : null
        };
    }

    public void Remove(Guid id) => File.Delete(Package(id));
    public ISkinSounds OpenSounds(Guid id, CancellationToken token, bool menu = false) =>
        SkinSounds.Open(Package(id), token, menu);
}
