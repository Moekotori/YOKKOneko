using YokkoNeko.Core;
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

public sealed class SkinStore(string folder, Func<byte[], SkinPixels> decode, OpenSkinCatalog? openLazer = null,
    ISkinConverter? converter = null) : ISkinStore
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
                // Older profiles used an empty ID for the retired original stage.
                return selection with
                {
                    Four = selection.Four == Guid.Empty ? NoteThemes[0].Id : selection.Four,
                    Seven = selection.Seven == Guid.Empty ? NoteThemes[0].Id : selection.Seven,
                    Bms = selection.Bms.Forget(Guid.Empty)
                };
        }
        catch (JsonException) { }
        return new(NoteThemes[0].Id, NoteThemes[0].Id);
    }

    public void Save(SkinSelection selection)
    {
        Directory.CreateDirectory(folder);
        string temp = Preferences + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(selection, SkinJson.Default.SkinSelection));
        File.Move(temp, Preferences, true);
    }

    private static SkinInfo Info(Guid id, SkinDefinition d)
    {
        if (d.Deck is not { } design)
            return new(id, d.Name, d.Author, d.SourceFormat ?? d.Format, d.Modes.Select(m => m.Keys).ToArray());
        int keys = design.Keys;
        int[] counts = keys == 9 ? [9] : [new BmsLayout(keys, true).Lanes, new BmsLayout(keys, false).Lanes];
        return new(id, d.Name, d.Author, d.Format, counts) { DeckKeys = keys };
    }

    private static SkinDefinition ReadDefinition(ZipArchive zip)
    {
        if (zip.GetEntry("skin.json") is not { Length: <= 4194304 } entry)
            throw new InvalidDataException("issue.skin.index");
        using var stream = entry.Open();
        try { return JsonSerializer.Deserialize(stream, SkinJson.Default.SkinDefinition)
            ?? throw new InvalidDataException("issue.skin.empty_index"); }
        catch (JsonException ex) { throw new InvalidDataException("issue.skin.index", ex); }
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
            _ => throw new InvalidDataException("issue.skin.databases")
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
            if (openLazer == null) throw new InvalidDataException("issue.skin.platform");
            var parts = configuration?.Split('/', 2);
            var catalog = openLazer(path, parts?[0], token);
            if (catalog.Source == null) return (null, catalog.Choices);
            selected = catalog.Source;
            prefix = parts?[0] + "/";
            configuration = parts is { Length: 2 } ? parts[1] : null;
        }
        using var raw = selected ?? new SkinSource(path, token);
        using var malody = selected == null ? MalodyPackage.Open(raw, path, converter, token) : null;
        var source = malody?.Source ?? raw;
        if (configuration == null && source.Choices(prefix) is { Length: > 0 } choices)
            return (null, choices);
        SkinDefinition Read(bool standard) => source.Read(standard, configuration) with { SourceFormat = malody?.Format };
        var definition = Read(false);
        var item = TryInstall(source, definition, token);
        if (item == null && definition.Format == "osu!mania")
            item = TryInstall(source, Read(true), token);
        return (item ?? throw new InvalidDataException("issue.skin.decoded_size"), []);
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
                        throw new InvalidDataException("issue.skin.model_size");
                }
                long bytesLeft = 128 << 20;
                var sizes = new Dictionary<int, long>();
                IEnumerable<IEnumerable<int>> groups = definition.Deck is { } design
                    ? [design.Images()] : definition.Modes.Select(Used);
                foreach (var group in groups)
                {
                    long pixels = 0;
                    foreach (int index in group)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!sizes.TryGetValue(index, out var count))
                        {
                            byte[] data = source.ImageBytes(index);
                            if ((bytesLeft -= data.Length) < 0) throw new InvalidDataException("issue.skin.images_size");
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
            token.ThrowIfCancellationRequested();
            File.Move(temp, Package(id));
            return Info(id, definition);
        }
        finally { File.Delete(temp); }
    }

    public IReadOnlyList<SkinInfo> BmsThemes { get; } = [Orbit.Info, Aerial.Info, GenericTheme.Info];
    public PreparedSkin PrepareBms(Guid id, BmsLayout layout, BmsHoldMode holds, CancellationToken token)
    {
        if (id == Orbit.Info.Id) return Orbit.Load(layout, holds, decode, token);
        if (id == Aerial.Info.Id) return Aerial.Load(layout, holds, decode, token);
        if (id == GenericTheme.Info.Id) return GenericTheme.Load(layout, holds, decode, token);
        using var zip = ZipFile.OpenRead(Package(id));
        var definition = ReadDefinition(zip);
        if (definition.Deck == null && layout.Lanes is 4 or 7)
            return PrepareInstalled(id, layout.Lanes, zip, definition, token);
        if (definition.Deck is not { } deck || deck.Keys != layout.Keys)
            throw new InvalidDataException("issue.skin.bms");
        var sheets = DecodeSheets(zip, deck.Images(), token);
        return ImportedDeck.Apply(id, deck, Orbit.Load(layout, holds, decode, token), sheets, holds, token);
    }

    public IReadOnlyList<SkinInfo> NoteThemes => Skins.NoteThemes.All;

    public PreparedSkin Prepare(Guid id, int keys, CancellationToken token)
    {
        if (NoteThemes.Any(t => t.Id == id)) return Skins.NoteThemes.Load(id, keys, decode, token);
        using var zip = ZipFile.OpenRead(Package(id));
        return PrepareInstalled(id, keys, zip, ReadDefinition(zip), token);
    }

    private PreparedSkin PrepareInstalled(Guid id, int keys, ZipArchive zip, SkinDefinition definition, CancellationToken token)
    {
        var mode = definition.Modes.FirstOrDefault(m => m.Keys == keys)
            ?? throw new InvalidDataException(Issue.With("issue.skin.mode", $"{keys}"));
        var images = DecodeSheets(zip, Used(mode), token);
        return new(mode, images)
        {
            Mania = definition.Format == "osu!mania" ? ManiaDisplay.Measure(mode, images, definition.ImageNames, token) : null,
            ImageNames = definition.ImageNames, Id = id, PackageId = id,
            CreateActorUpdate = mode.Scripts is { } scripts ? () => new LiveNoteSkin(scripts).Update : null
        };
    }

    private Dictionary<int, SkinPixels> DecodeSheets(ZipArchive zip, IEnumerable<int> indices, CancellationToken token)
    {
        var images = new Dictionary<int, SkinPixels>();
        long pixels = 0;
        foreach (int index in indices)
        {
            token.ThrowIfCancellationRequested();
            if (zip.GetEntry(index.ToString()) is not { Length: <= SkinSource.MaxImageBytes } entry)
                throw new InvalidDataException("issue.skin.image_missing");
            byte[] data = new byte[entry.Length];
            using (var stream = entry.Open()) stream.ReadExactly(data);
            if ((pixels += SkinImageHeader.PixelCount(data)) > MaxPixels) throw new InvalidDataException("issue.skin.textures");
            images.Add(index, LegacyTiff.Matches(data) ? LegacyTiff.Read(data).Decode(data) : decode(data));
        }
        return images;
    }

    public bool CanExport => converter != null;
    public void Export(Guid id, int keys, SkinLayout layout, string path, CancellationToken token)
    {
        if (converter == null) throw new NotSupportedException("issue.system.unavailable");
        var info = NoteThemes.FirstOrDefault(t => t.Id == id);
        if (info != null)
        {
            SkinExport.Write(converter, info, Prepare(id, keys, token), layout, null, path, token);
            return;
        }
        using var zip = ZipFile.OpenRead(Package(id));
        var definition = ReadDefinition(zip);
        var skin = PrepareInstalled(id, keys, zip, definition, token);
        SkinExport.Write(converter, Info(id, definition), skin, layout, zip, path, token);
    }

    public void Remove(Guid id) => File.Delete(Package(id));
    public ISkinSounds OpenSounds(Guid id, CancellationToken token) =>
        SkinSounds.Open(Package(id), token);
}
