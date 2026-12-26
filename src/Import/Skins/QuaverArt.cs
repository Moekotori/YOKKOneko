using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// External packs use 4k/7k/SharedK. Keys4/Keys7/KeysShared are the resource names.
internal sealed class QuaverArt
{
    private static readonly Regex ModePath = new(
        @"(?:^|/)(4k|7k|sharedk|keys4|keys7|keysshared)/(?:hitobjects/note-|receptors/receptor-)[^/]+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Sheet = new(@"@([0-9]{1,3})x([0-9]{1,3})$",
        RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly string[] Snaps = ["", "-2nd", "-3rd", "-4th", "-6th", "-8th", "-12th", "-16th", "-48th"];
    private readonly Dictionary<string, (string Path, int Rows, int Columns)> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly SkinSource source;

    internal static string? Root(string path)
    {
        var match = ModePath.Match(path);
        return match.Success ? path[..match.Groups[1].Index] : null;
    }

    public QuaverArt(SkinSource source)
    {
        this.source = source;
        foreach (string path in source.Names.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp")) continue;
            var stem = path[..path.LastIndexOf('.')].ToLowerInvariant();
            stem = stem.Split('/')[0] switch
            {
                "keys4" => "4k" + stem[5..], "keys7" => "7k" + stem[5..],
                "keysshared" => "sharedk" + stem[10..], _ => stem
            };
            // Quaver's @RxC is rows first, unlike Etterna's CxR.
            var sheet = Sheet.Match(stem);
            if (!sheet.Success) images.TryAdd(stem, (path, 1, 1));
            else
            {
                int rows = int.Parse(sheet.Groups[1].Value), columns = int.Parse(sheet.Groups[2].Value);
                if (rows is > 0 and <= 256 && columns is > 0 and <= 256 && rows * columns <= 4096)
                    images[stem[..sheet.Index]] = (path, rows, columns);
            }
        }
    }

    public Sprite? Background() => images.Keys.FirstOrDefault(k => k.StartsWith("backgrounds/", StringComparison.Ordinal))
        is { } name ? Get(name) : null;

    public Sprite? Get(string stem, float fps = 0)
    {
        if (!images.TryGetValue(stem, out var entry) && !images.TryGetValue("shared/" + stem, out entry)) return null;
        return new([source.Asset(entry.Path)], fps, entry.Columns, entry.Rows);
    }

    public Sprite? Note(string folder, string part, int lane, bool sheets, bool perLane, bool colors)
    {
        string path = $"{folder}/hitobjects/note-";
        string stem = $"{path}{part}-{lane}";
        string sheet = path + (part == "holdhitobject" ? "holdobject" : part) + "-sheet";
        var image = Get(stem);
        if (sheets || image == null)
        {
            var atlas = perLane ? Get($"{sheet}-{lane}") : Get(sheet);
            atlas ??= perLane ? Get(sheet) : Get($"{sheet}-{lane}");
            if (atlas != null) return atlas with { Snap = true, BeatColors = colors };
        }
        if (image == null || !colors) return image;
        int[] frames = new int[Snaps.Length];
        frames[0] = image.Frames[0];
        for (int i = 1; i < frames.Length; i++)
            frames[i] = Get(stem + Snaps[i])?.Frames[0] ?? frames[0];
        return image with { Frames = frames, Snap = true, BeatColors = true };
    }

    public DigitFont? Digits(string name)
    {
        var glyphs = new Sprite?[DigitFont.Characters.Length];
        for (int i = 0; i < 10; i++)
        {
            glyphs[i] = Get($"numbers/{name}-{i}");
            if (glyphs[i] == null) return null;
        }
        glyphs[10] = Get($"numbers/{name}-decimal");
        glyphs[11] = Get($"numbers/{name}-percent");
        return new(glyphs, 0);
    }
}
