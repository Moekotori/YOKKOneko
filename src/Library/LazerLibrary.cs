using Realms;
using Realms.Exceptions;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

internal static class LazerLibrary
{
    public static void Read(string database, ScanBuilder scan, CancellationToken token)
    {
        string root = Path.GetDirectoryName(database)!;
        if (!Directory.Exists(Path.Combine(root, "files")))
        {
            scan.Incomplete(database, "Missing lazer files directory.");
            return;
        }

        try
        {
            // Dynamic read-only access never migrates the player's schema. No Realm
            // object crosses a thread boundary or survives publication of the index.
            using var db = Realm.GetInstance(new RealmConfiguration(database)
            {
                IsReadOnly = true,
                IsDynamic = true
            });
            scan.Collections.ReadLazer(db, token);
            var pending = new List<(FileInfo File, string Sha, string Md5, ChartMetadata Metadata)>();
            foreach (var set in db.DynamicApi.All("BeatmapSet"))
            {
                token.ThrowIfCancellationRequested();
                var data = set.DynamicApi;
                if (data.Get<bool>("DeletePending")) continue;
                int setId = data.Get<int>("OnlineID");
                Guid localId = data.Get<Guid>("ID");
                var files = new LazerFiles(root);
                pending.Clear();
                foreach (var item in data.GetList<IRealmObject>("Beatmaps"))
                {
                    token.ThrowIfCancellationRequested();
                    var map = item.DynamicApi;
                    if (map.Get<bool>("Hidden")) continue;
                    string hash = map.Get<string>("Hash");
                    if (files.Blob(hash) is not { } path)
                    {
                        scan.Error(new(database), "Invalid lazer chart hash.");
                        continue;
                    }

                    try
                    {
                        var metadata = LazerMetadata.Read(map, setId);
                        if (metadata == null)
                        {
                            scan.Skip();
                            continue;
                        }
                        var file = new FileInfo(path);
                        if (!file.Exists || file.Length == 0)
                        {
                            scan.Error(new(path), "Missing or empty lazer chart.");
                            continue;
                        }
                        files.Request(metadata.AudioName);
                        files.Request(metadata.BackgroundName);
                        pending.Add((file, hash.ToUpperInvariant(), map.Get<string>("MD5Hash"), metadata));
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        scan.Error(new(path), e.Message);
                    }
                }

                files.Resolve(data, token);
                foreach (var (file, sha, md5, metadata) in pending)
                {
                    scan.Add(new(ChartSource.Lazer, new(file.FullName), sha, metadata,
                        files.Get(metadata.AudioName), files.Get(metadata.BackgroundName), null,
                        file.Length, file.LastWriteTimeUtc.Ticks, md5, localId) { LazerDatabase = database });
                }
            }
        }
        catch (Exception e) when (e is RealmException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or InvalidCastException or DllNotFoundException or BadImageFormatException)
        {
            scan.Incomplete(database, e.Message);
        }
    }
}
