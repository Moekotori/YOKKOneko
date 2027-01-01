using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class BmsIndexChecks
{
    public static async Task Run(DirectoryInfo root, string mania)
    {
        var source = root.CreateSubdirectory("Songs");
        string profile = root.CreateSubdirectory("Profile").FullName;
        File.WriteAllText(Path.Combine(source.FullName, "other.osu"), mania);
        File.WriteAllText(Path.Combine(source.FullName, "music.ogg"), "");
        const string chart = "#TITLE Legacy\n#RANK 1\n#DEFEXRANK 101.25\n#TOTAL 453.75\n#WAV01 a.wav\n#00111:01";
        File.WriteAllText(Path.Combine(source.FullName, "local.bms"), chart);
        using (var archive = ZipFile.Open(Path.Combine(source.FullName, "pack.zip"), ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry("packed.bme").Open()))
            writer.Write(chart.Replace("Legacy", "Archive"));
        var sources = LibrarySources.Read(profile).Select(source.FullName);
        using (var mount = await MountedSongs.OpenAsync(profile, sources, ""))
            if (mount.Read(null).Songs.Charts.Length != 3) throw new Exception("BMS cache fixture");

        MakeOldSnapshot(Directory.GetFiles(Path.Combine(profile, "index"), "*.ynlib").Single());
        using (var old = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
        {
            if (old.Read(null).Reused != 3) throw new Exception("BMS old index no longer readable");
            await old.Validation.WaitAsync(TimeSpan.FromSeconds(3));
            var updated = old.Read(null);
            if (updated.Reused != 1 || updated.Songs.Charts.Count(c => c.Metadata.BmsRank == 2) != 2)
                throw new Exception("BMS refresh must include loose files and ZIPs while preserving osu! entries");
        }
        using var fresh = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse);
        if (fresh.Read(null).Reused != 3) throw new Exception("new BMS index not reused");
        await fresh.Validation.WaitAsync(TimeSpan.FromSeconds(3));
        if (fresh.Changed) throw new Exception("BMS index migrated more than once");
    }

    // Previous BMS header tag, with the pre-DEFEXRANK value in both rank fields.
    private static void MakeOldSnapshot(string file)
    {
        byte[] bytes = File.ReadAllBytes(file);
        Span<byte> payload = bytes.AsSpan(40);
        ReadOnlySpan<byte> header = [1, 2, 0, 0, 0, 4, 1, .. BitConverter.GetBytes(101.25),
            1, .. BitConverter.GetBytes(453.75), 1, 2];
        for (int i = 0; i < 2; i++)
        {
            int at = payload.IndexOf(header);
            if (at < 0) throw new Exception("missing BMS index fixture");
            payload[at + 1] = 1;
            payload[at + 5] = 3;
            BitConverter.TryWriteBytes(payload[(at + 7)..], 1d);
            payload[at + header.Length - 2] = 0;
        }
        SHA256.HashData(payload, bytes.AsSpan(8, 32));
        File.WriteAllBytes(file, bytes);
    }
}
