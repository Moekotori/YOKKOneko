using Realms;
using Realms.Exceptions;

namespace YokkoNeko.Library.Replays;

// Resolve Score.Files while the read transaction is alive. Never guess the
// extension of a blob by crawling files/, or follow a filename out of Realm.
internal static class LazerReplays
{
    public static void Collect(string database, Func<ReplayCandidate, bool> add, CancellationToken token)
    {
        try
        {
            var blobs = new LazerFiles(Path.GetDirectoryName(database)!);
            using var db = Realm.GetInstance(new RealmConfiguration(database)
                { IsReadOnly = true, IsDynamic = true });
            foreach (var item in db.DynamicApi.All("Score").Filter("DeletePending == false AND Ruleset.ShortName == 'mania'"))
            {
                token.ThrowIfCancellationRequested();
                foreach (var usage in item.DynamicApi.GetList<IEmbeddedObject>("Files"))
                {
                    var file = usage.DynamicApi;
                    string name = file.Get<string>("Filename");
                    if (!name.EndsWith(".osr", StringComparison.OrdinalIgnoreCase)) continue;
                    string hash = file.Get<IRealmObject>("File").DynamicApi.Get<string>("Hash");
                    if (blobs.Blob(hash) is { } path && File.Exists(path) &&
                        !add(Describe(item.DynamicApi, path, Path.GetFileName(name)))) return;
                }
            }
        }
        catch (Exception ex) when (ex is RealmException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or InvalidCastException or DllNotFoundException or BadImageFormatException)
        {
            throw new InvalidDataException("issue.lazer.replays", ex);
        }
    }

    private static ReplayCandidate Describe(DynamicObjectApi score, string path, string name)
    {
        try
        {
            if (score.Get<IRealmObject>("BeatmapInfo") is { } map)
            {
                var data = map.DynamicApi;
                var metadata = data.Get<IRealmObject>("Metadata").DynamicApi;
                var title = metadata.Get<string>("TitleUnicode");
                return new(path, name, string.IsNullOrWhiteSpace(title) ? metadata.Get<string>("Title") : title,
                    data.Get<string>("DifficultyName"));
            }
        }
        catch (Exception e) when (e is RealmException or ArgumentException or KeyNotFoundException or
            InvalidOperationException or InvalidCastException) { }
        return new(path, name);
    }
}
