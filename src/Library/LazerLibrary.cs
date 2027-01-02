using Realms;
using Realms.Exceptions;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

internal static class LazerLibrary
{
    private readonly record struct Pending(LibraryFile File, long Size, long Modified, string Sha,
        string Md5, ChartMetadata Metadata, IndexedChart? Previous);

    public static void Read(string database, ScanBuilder scan, CancellationToken token, LazerDelta? delta)
    {
        string root = Path.GetDirectoryName(database)!;
        if (!Directory.Exists(Path.Combine(root, "files")))
        {
            scan.Incomplete(database, "issue.lazer.files");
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
            var pending = new List<Pending>();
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
                        scan.Error(new(database), "issue.lazer.hash");
                        continue;
                    }

                    try
                    {
                        if (LazerMetadata.Read(map, setId, data, path, hash, token) is not { } record)
                        {
                            scan.Skip();
                            continue;
                        }
                        var (metadata, md5) = record;
                        var previous = delta?.Chart(path);
                        var file = previous == null ? new FileInfo(path) : null;
                        if (file != null && (!file.Exists || file.Length == 0))
                        {
                            scan.Error(new(path), "issue.lazer.empty");
                            continue;
                        }
                        files.Request(metadata.AudioName);
                        files.Request(metadata.BackgroundName);
                        pending.Add(new(previous?.File ?? new(file!.FullName), previous?.FileSize ?? file!.Length,
                            previous?.LastWriteUtcTicks ?? file!.LastWriteTimeUtc.Ticks,
                            previous?.Sha256 ?? hash.ToUpperInvariant(), md5, metadata, previous));
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        scan.Error(new(path), Runtime.FailureReason.Describe(e));
                    }
                }

                files.Resolve(data, token, delta);
                // Conversions can ship a title screen without declaring a background event.
                // Leave sibling difficulty artwork ahead of any inferred set image.
                LibraryFile? fallback = null;
                if (pending.Count > 0 && !pending.Exists(p => files.Get(p.Metadata.BackgroundName) != null))
                    fallback = files.FindCover(data, token, pending.TrueForAll(p =>
                        string.Equals(p.Metadata.Osu?.Source, "BMS", StringComparison.OrdinalIgnoreCase)));
                foreach (var (file, size, modified, sha, md5, metadata, previous) in pending)
                {
                    var audio = files.Get(metadata.AudioName);
                    var image = files.Get(metadata.BackgroundName) ?? fallback;
                    if (previous != null && previous.LazerSetId == localId && previous.OsuMd5 == md5 &&
                        previous.Metadata == metadata && previous.Audio == audio && previous.Background == image)
                    {
                        scan.Reuse();
                        scan.Add(previous);
                    }
                    else scan.Add(new(ChartSource.Lazer, file, sha, metadata, audio, image, null,
                        size, modified, md5, localId) { LazerDatabase = database });
                }
            }
        }
        catch (Exception e) when (e is RealmException or ArgumentException or InvalidOperationException
            or KeyNotFoundException or MissingMemberException or InvalidCastException or DllNotFoundException or BadImageFormatException)
        {
            scan.Incomplete(database, Runtime.FailureReason.Describe(e));
        }
    }
}
