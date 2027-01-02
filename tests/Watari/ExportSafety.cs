using System.IO.Compression;
using YokkoNeko.Import.Skins;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal sealed class ExportSafety : ISkinConverter
{
    public static void Check(string folder, Func<byte[], SkinPixels> decode)
    {
        var store = new SkinStore(folder, decode, converter: new ExportSafety());
        var session = new SkinSession(store);
        var view = session.Open(default);
        string target = Path.Combine(folder, "existing.osk");
        File.WriteAllText(target, "original");
        var id = view.Selection.Selected;
        var keys = view.Selection.Keys;
        Fails<InvalidOperationException>(() => session.ExportCurrent(Guid.NewGuid(), keys, target, default));
        Fails<InvalidOperationException>(() => session.ExportCurrent(id, keys == 4 ? 7 : 4, target, default));
        Fails<InvalidDataException>(() => session.ExportCurrent(id, keys, target + ".txt", default));
        Fails<OperationCanceledException>(() => session.ExportCurrent(id, keys, target, new(true)));
        Fails<InvalidDataException>(() => session.ExportCurrent(id, keys, target, default));
        if (File.ReadAllText(target) != "original" || Directory.EnumerateFiles(folder, "*.tmp").Any())
            throw new Exception("A rejected export left a temporary file or replaced the destination");
    }

    private static void Fails<T>(Action run) where T : Exception
    {
        try { run(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }

    public static void CheckDamagedImport(SkinStore store, string folder)
    {
        foreach (string extension in new[] { ".msp", ".msz" })
        {
            string path = Path.Combine(folder, "damaged" + extension);
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var entry = zip.CreateEntry(extension == ".msp" ? "info.asm" : "script-key-4K.mui").Open())
                entry.Write([0x0a, 0x80, 0x80]);
            Fails<InvalidDataException>(() => store.Install(path, null, default));
        }
        if (store.List().Length != 0 || Directory.EnumerateFiles(folder, "*.tmp").Any())
            throw new Exception("Damaged import left a partial skin");
    }

    public void Convert(SkinInfo info, PreparedSkin skin, SkinLayout layout, IReadOnlyDictionary<string, byte[]> sounds,
        string extension, Action<string, byte[]> write, CancellationToken token)
    {
        write("skin.ini", [1]);
        write("../bad.png", [2]);
    }

    public IReadOnlyDictionary<string, byte[]> ReadMalody(SkinSource source, string root, CancellationToken token)
        => throw new NotSupportedException();
}
