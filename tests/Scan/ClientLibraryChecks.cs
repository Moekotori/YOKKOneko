using System.Runtime.InteropServices;
using YokkoNeko.Library.Discovery;
using YokkoNeko.Library.Selection;
using YokkoNeko.Windows.Library;

internal static class ClientLibraryChecks
{
    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("yokko-clients-");
        try
        {
            var lr2 = temp.CreateSubdirectory("LR2beta3");
            var raja = temp.CreateSubdirectory("beatoraja");
            var songs = temp.CreateSubdirectory("曲庫");
            var pack = songs.CreateSubdirectory("Set");
            var other = temp.CreateSubdirectory("DP");
            var profile = temp.CreateSubdirectory("Profile").FullName;
            var config = Path.Combine(raja.FullName, "config_sys.json");
            File.WriteAllText(config, """{"bmsroot":["../曲庫", "../曲庫/Set", "../DP", "//invalid/share", ".."]}""");
            var xml = Path.Combine(lr2.CreateSubdirectory("LR2files/Config").FullName, "config.xml");
            File.WriteAllText(xml, """<config><bmsroot><folder path="../曲庫"/></bmsroot></config>""");
            if (!Probe(raja).SetEquals([songs.FullName, other.FullName]) || !Probe(lr2).SetEquals([songs.FullName]))
                throw new Exception("Client root discovery or nested duplicate");
            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(xml, "<invalid");
                var db = Path.Combine(lr2.CreateSubdirectory("LR2files/Database").FullName, "song.db");
                Fixture(db);
                var bytes = File.ReadAllBytes(db);
                if (!Probe(lr2).SetEquals([songs.FullName]) || !File.ReadAllBytes(db).SequenceEqual(bytes))
                    throw new Exception("Read-only LR2 database fallback");
                var found = LocalLibraries.Find([songs.FullName], profile, lr2.FullName, BmsDatabase.Folders, default);
                if (!found.Any(row => row.SourceIndex == 0 && row.Name == "LR2")) throw new Exception("LR2 source");
                found = LocalLibraries.Find([songs.FullName], profile, raja.FullName, BmsDatabase.Folders, default);
                var shared = found.Single(row => row.Target == songs.FullName);
                if (shared.SourceIndex != 0 || !shared.Name.Contains("LR2") || !shared.Name.Contains("beatoraja"))
                    throw new Exception("Shared folders must only be offered once");
            }
            const string bms = "#TITLE Test\n#BPM 150\n#STAGEFILE cover.png\n#WAV01 a.wav\n#00111:01";
            File.WriteAllText(Path.Combine(pack.FullName, "test.bms"), bms);
            File.WriteAllBytes(Path.Combine(pack.FullName, "cover.png"), [1]);
            File.WriteAllText(Path.Combine(other.FullName, "other.bms"), bms.Replace("Test", "Other"));
            var sources = LibrarySources.Read(profile).MountLibraries([songs.FullName, other.FullName, songs.FullName]);
            using var mounted = await MountedSongs.OpenAsync(profile, sources, "");
            if (sources.Roots.Length != 2 || mounted.Read(null).Songs.Charts.Length != 2 ||
                SourceSummary.Read(profile, songs.FullName, mounted, default).Artwork.Single().Background?.Path !=
                    Path.Combine(pack.FullName, "cover.png"))
                throw new Exception("Combined mounts or source-specific artwork");
            File.WriteAllText(Path.Combine(other.FullName, "new.bms"), bms.Replace("Test", "Added"));
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            while (!mounted.Changed) await Task.Delay(20, limit.Token);
            if (mounted.Read(null).Songs.Charts.Length != 3 ||
                SourceSummary.Read(profile, other.FullName, mounted, default).Charts != 2)
                throw new Exception("Automatic BMS update");
            Console.WriteLine("Client locations, multi-root sync and cover selection passed");
        }
        finally { temp.Delete(true); }
    }

    private static HashSet<string> Probe(DirectoryInfo client)
    {
        var result = new HashSet<string>();
        LocalLibraries.ProbeClient(client.FullName, (_, folder) => result.Add(folder), BmsDatabase.Folders, default);
        return result;
    }

    private static void Fixture(string path)
    {
        if (sqlite3_open(path, out var db) != 0) throw new Exception("Create fixture");
        try
        {
            const string sql = "CREATE TABLE folder(path TEXT); INSERT INTO folder VALUES('../曲庫/'),('../曲庫/Set/');";
            if (sqlite3_exec(db, sql, 0, 0, 0) != 0) throw new Exception("Write fixture");
        }
        finally { sqlite3_close(db); }
    }

    [DllImport("winsqlite3.dll")] private static extern int sqlite3_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out nint db);
    [DllImport("winsqlite3.dll")] private static extern int sqlite3_exec(nint db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, nint callback, nint data, nint error);
    [DllImport("winsqlite3.dll")] private static extern int sqlite3_close(nint db);
}
