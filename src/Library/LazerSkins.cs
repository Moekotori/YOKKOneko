using Realms;
using Realms.Exceptions;
using YokkoNeko.Import.Skins;

namespace YokkoNeko.Library;

// The picker holds an ID, never a live Realm reference or a row number. Reopen the
// chosen skin on the import worker and keep the original files in the lazer store.
public static class LazerSkins
{
    public static (SkinSource? Source, (string Id, string Label)[] Choices) Open(
        string database, string? id, CancellationToken token)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(database))!;
        if (!File.Exists(database) || !Directory.Exists(Path.Combine(folder, "files")))
            throw new InvalidDataException("请选择与 files 文件夹同级的 lazer 数据库。");
        var options = new List<(string Id, string Label)>();
        try
        {
            using var db = Realm.GetInstance(new RealmConfiguration(database) { IsReadOnly = true, IsDynamic = true });
            foreach (var skin in db.DynamicApi.All("Skin"))
            {
                token.ThrowIfCancellationRequested();
                var data = skin.DynamicApi;
                if (data.Get<bool>("DeletePending")) continue;
                string key = data.Get<Guid>("ID").ToString("N");
                if (id != null && key != id) continue;
                var files = data.GetList<IEmbeddedObject>("Files");
                if (files.Count == 0) continue;
                string label = data.Get<string>("Name");
                if (id != null) return (new SkinSource(label, Entries(files, folder, token), token), []);
                options.Add((key, label));
            }
        }
        catch (Exception ex) when (ex is RealmException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or InvalidCastException)
        {
            throw new InvalidDataException("无法只读打开该 lazer 皮肤库，请检查数据库版本或先导出 .osk。", ex);
        }
        if (id != null) throw new InvalidDataException("所选皮肤已不存在，请重新打开皮肤库。");
        if (options.Count == 0) throw new InvalidDataException("该 lazer 库中没有自定义皮肤。");
        return (null, options.OrderBy(c => c.Label, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private static IEnumerable<(string Key, string File)> Entries(
        IList<IEmbeddedObject> files, string folder, CancellationToken token)
    {
        var assets = new LazerFiles(folder);
        foreach (var item in files)
        {
            token.ThrowIfCancellationRequested();
            var entry = item.DynamicApi;
            string key = entry.Get<string>("Filename");
            string hash = entry.Get<IRealmObject>("File").DynamicApi.Get<string>("Hash");
            if (assets.Blob(hash) is { } path && File.Exists(path)) yield return (key, path);
        }
    }
}
