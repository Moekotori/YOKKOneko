using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class SimfileScrollIndexChecks
{
    public static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("neko-warp-index-");
        try
        {
            var songs = root.CreateSubdirectory("songs").FullName;
            var sources = LibrarySources.Read(root.FullName).Select(songs);
            Task<MountedSongs> Open() => MountedSongs.OpenAsync(root.FullName, sources, "");
            const string chart = """
                #TITLE:Warp;#VERSION:0.60;#MUSIC:a.wav;#BPMS:0=120;#WARPS:1=3;
                #NOTEDATA:;#STEPSTYPE:dance-single;#NOTES:
                1000,
                0100;
                """;
            File.WriteAllText(Path.Combine(songs, "loose.SSC"), chart);
            File.WriteAllBytes(Path.Combine(songs, "a.wav"), [1]);
            using (var zip = ZipFile.Open(Path.Combine(songs, "set.smzip"), ZipArchiveMode.Create))
            {
                using (var audio = zip.CreateEntry("a.wav").Open()) audio.WriteByte(1);
                using (var sm = new StreamWriter(zip.CreateEntry("other.sm").Open()))
                    sm.Write("#TITLE:Other;#MUSIC:a.wav;#BPMS:0=120;#NOTES:dance-single::Hard:5:0:1000;");
                using var ssc = new StreamWriter(zip.CreateEntry("legacy.ssc").Open());
                ssc.Write(chart.Replace("Warp", "Pack").Replace("0100", "0010"));
            }
            using (var cold = await Open())
                if (cold.Read(null).Songs.Charts.Length != 3) throw new Exception("Simfile cache fixture");
            RestoreOldTags(Directory.GetFiles(Path.Combine(root.FullName, "index"), "*.ynlib").Single());
            using (var loaded = await Open())
            {
                var view = loaded.Read(null);
                if (view.Reused != 0 || view.Songs.Charts.Count(c => c.Metadata.EndTimeMs == 1000) != 2)
                    throw new Exception("Re-read loose and archived simfiles");
            }
            using var warm = await Open();
            if (warm.Read(null).Reused != 3) throw new Exception("Repeated simfile index migration");
            Console.WriteLine("SM/SSC layout cache upgrade and reuse passed");
        }
        finally { root.Delete(true); }
    }

    private static void RestoreOldTags(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var payload = bytes.AsSpan(40);
        // Difficulty zero, no BMS rank, revision tag, then a new Etterna replay key.
        ReadOnlySpan<byte> signature = [0, 0, 0, 0, 0, 6, 1, 41, (byte)'X'];
        for (int i = 0; i < 3; i++)
        {
            int start = payload.IndexOf(signature);
            if (start < 0) throw new Exception("Missing simfile cache marker");
            payload[start + 5] = i == 0 ? (byte)5 : (byte)0;
        }
        SHA256.HashData(payload, bytes.AsSpan(8, 32));
        File.WriteAllBytes(path, bytes);
    }
}
