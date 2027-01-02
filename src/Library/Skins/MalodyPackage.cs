using YokkoNeko.Import.Skins;

namespace YokkoNeko.Library.Skins;

// Keep Malody's source label, but install only the projected gameplay assets.
// The resulting skin works even on a machine without the converter or the source archive.
internal sealed record MalodyPackage(SkinSource Source, string Format) : IDisposable
{
    public static MalodyPackage? Open(SkinSource raw, string path, ISkinConverter? converter, CancellationToken token)
    {
        bool dedicated = !Directory.Exists(path) && Path.GetExtension(path).ToLowerInvariant() is ".msz" or ".msp";
        if (!dedicated && raw.Configurations.Length > 0) return null;
        string? marker = raw.IndexedNames.Where(key => SkinSource.IsMalodyConfiguration(Path.GetFileName(key)))
            .MinBy(key => key.Length);
        if (marker == null)
        {
            if (dedicated) throw new InvalidDataException("issue.skin.notes");
            return null;
        }
        if (converter == null) throw new NotSupportedException("issue.system.unavailable");
        string root = marker[..(marker.LastIndexOf('/') + 1)];
        var entries = converter.ReadMalody(raw, root, token);
        string name = Path.GetFileNameWithoutExtension(path);
        var source = new SkinSource(name, entries, token);
        return new(source, marker.EndsWith(".asm", StringComparison.OrdinalIgnoreCase) ? "Malody V" : "Malody");
    }

    public void Dispose() => Source.Dispose();
}
