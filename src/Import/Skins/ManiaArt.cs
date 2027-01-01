using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// The selected variant owns its local assets. Fall back only within the indexed skin root.
internal sealed class ManiaArt(SkinSource source, IniSection general, bool preferStandard, string presetFolder)
{
    private static readonly string[] standard = [".png", "@2x.png", ".jpg", "@2x.jpg", ".jpeg", "@2x.jpeg", ".webp", "@2x.webp"];
    private static readonly string[] retina = ["@2x.png", ".png", "@2x.jpg", ".jpg", "@2x.jpeg", ".jpeg", "@2x.webp", ".webp"];
    private readonly Dictionary<string, Sprite?> cache = new(StringComparer.OrdinalIgnoreCase);

    public Sprite? Get(string key, bool flip = false)
    {
        key = key.Replace('\\', '/').Trim('"');
        if (key.StartsWith("./")) key = key[2..];
        if (Path.GetExtension(key).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp")
            key = key[..key.LastIndexOf('.')];
        if (key.EndsWith("@2x", StringComparison.OrdinalIgnoreCase)) key = key[..^3];
        var image = presetFolder.Length > 0 && !key.StartsWith(presetFolder, StringComparison.OrdinalIgnoreCase)
            ? Resolve(presetFolder + key) ?? Resolve(key) : Resolve(key);
        return flip && image != null ? image with { Flip = true } : image;
    }

    private Sprite? Resolve(string key)
    {
        if (!cache.TryGetValue(key, out var sprite))
        {
            bool hd = false, firstHd = false;
            int? Find(string stem)
            {
                foreach (string suffix in preferStandard ? standard : retina)
                    if (source.Has(stem + suffix))
                    {
                        hd = suffix.StartsWith('@') || stem.EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
                        return source.Asset(stem + suffix);
                    }
                return null;
            }
            var frames = new List<int>();
            // Preserve a small alternative when HD burst sets exhaust the texture budget.
            bool bursts = Path.GetFileName(key).StartsWith("comboburst", StringComparison.OrdinalIgnoreCase);
            int limit = bursts ? (preferStandard ? 1 : 16) : 256;
            for (int i = 0; i < limit && Find($"{key}-{i}") is int id; i++)
            {
                if (i == 0) firstHd = hd;
                frames.Add(id);
            }
            if (frames.Count > 0) hd = firstHd;
            if (frames.Count == 0 && Find(key) is int staticFrame) frames.Add(staticFrame);
            float fps = general.Number("AnimationFramerate", 0, 0, 1000);
            sprite = frames.Count == 0 ? null : new(frames.ToArray(), fps > 0 ? fps : frames.Count, HiDpi: hd);
            cache.Add(key, sprite);
        }
        return sprite;
    }

    public Sprite? Named(IniSection section, string key, string fallback, bool flip = false) =>
        Get(section.Value(key, fallback), flip) ?? Get(fallback, flip);
}
