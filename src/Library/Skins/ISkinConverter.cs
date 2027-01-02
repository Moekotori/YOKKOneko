using YokkoNeko.Import.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Only indexed content crosses this boundary. The converter never receives filesystem paths.
public interface ISkinConverter
{
    IReadOnlyDictionary<string, byte[]> ReadMalody(SkinSource source, string root, CancellationToken token);
    void Convert(SkinInfo info, PreparedSkin skin, SkinLayout layout, IReadOnlyDictionary<string, byte[]> sounds,
        string extension, Action<string, byte[]> write, CancellationToken token);
}
