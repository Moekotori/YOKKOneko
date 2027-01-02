using System.IO.Compression;
using System.Text;
using YokkoNeko.Library.Selection;

internal static class PmsIndexChecks
{
    public static async Task Run(string pms, Func<string, string, byte[]> package)
    {
        var root = Directory.CreateTempSubdirectory("neko-pms-index-");
        try
        {
            string songs = root.CreateSubdirectory("Songs").FullName;
            string path = Path.Combine(songs, "mixed.zip");
            var sources = LibrarySources.Read(root.FullName).Select(songs);
            Task<MountedSongs> Open() => MountedSongs.OpenAsync(root.FullName, sources, "");
            void Make(string extension)
            {
                File.WriteAllBytes(path, package("first.bms", "#TITLE First\n#BPM 120\n#WAV01 sound.wav\n#00119:01\n"));
                using var zip = ZipFile.Open(path, ZipArchiveMode.Update);
                using var entry = zip.CreateEntry("set/nine." + extension, CompressionLevel.NoCompression).Open();
                entry.Write(Encoding.UTF8.GetBytes(pms));
            }

            // Model the membership of a pre-PMS cache without changing the ZIP's size or timestamp.
            Make("xms");
            var stamp = File.GetLastWriteTimeUtc(path);
            long length = new FileInfo(path).Length;
            using (var first = await Open())
                if (first.Read(null).Songs.Charts.Length != 1) throw new Exception("PMS: old ZIP fixture");
            string index = Directory.GetFiles(Path.Combine(root.FullName, "index"), "*.ynlib").Single();
            byte currentVersion = File.ReadAllBytes(index)[6];
            using (var file = File.OpenWrite(index))
            {
                file.Position = 6;
                file.WriteByte(4);
            }
            Make("pms");
            File.SetLastWriteTimeUtc(path, stamp);
            if (new FileInfo(path).Length != length) throw new Exception("PMS: fixture sizes differ");
            using (var updated = await Open())
            {
                var view = updated.Read(null);
                if (view.Songs.Nine != 1 || view.Songs.Charts.Length != 2 || view.Reused != 1)
                    throw new Exception($"PMS: expected one reused BMS and one new PMS, got {view.Reused} / {view.Songs.Nine}");
            }
            using var current = await Open();
            if (current.Read(null).Reused != 2 || File.ReadAllBytes(index)[6] != currentVersion)
                throw new Exception("PMS: upgraded index was not reused");
        }
        finally { root.Delete(true); }
    }
}
