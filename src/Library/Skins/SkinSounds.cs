using System.IO.Compression;
using YokkoNeko.Import.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Only fixed filenames are copied. A skin cannot choose a destination path.
internal sealed class SkinSounds : ISkinSounds
{
    private static readonly string[] names = SkinSoundBank.Names.ToArray();
    private static readonly string[] extensions = [".wav", ".ogg", ".mp3"];
    private readonly Dictionary<int, string> files = new();
    public IReadOnlyDictionary<int, string> Paths => files;
    private DirectoryInfo? folder;

    private static string? QuaverSound(string slot) => slot switch
    {
        "normal-hitnormal" => "hit", "normal-hitclap" => "hitclap",
        "normal-hitwhistle" => "hitwhistle", "normal-hitfinish" => "hitfinish",
        "combobreak" => "combobreak", _ => null
    };

    public static void Pack(SkinSource source, ZipArchive zip, string format)
    {
        int remaining = 16 << 20;
        foreach (string name in names)
        {
            string input = name;
            if (format == "Quaver")
            {
                if (QuaverSound(name) is not { } sound) continue;
                input = $"SFX/sound-{sound}";
            }
            foreach (string ext in extensions)
            {
                string path = name + ext;
                byte[]? bytes;
                try { bytes = source.SoundBytes(input + ext); }
                catch (InvalidDataException) { continue; }
                if (bytes == null || bytes.Length == 0 || bytes.Length > remaining) continue;
                remaining -= bytes.Length;
                using var output = zip.CreateEntry("sounds/" + path, CompressionLevel.NoCompression).Open();
                output.Write(bytes);
                break;
            }
        }
    }

    internal static IEnumerable<(int Slot, string Name, byte[] Data)> Read(ZipArchive zip, CancellationToken token)
    {
        int remaining = 16 << 20;
        for (int slot = 0; slot < names.Length; slot++)
            foreach (string ext in extensions)
            {
                token.ThrowIfCancellationRequested();
                string name = names[slot] + ext;
                if (zip.GetEntry("sounds/" + name) is not { Length: > 0 and <= 4194304 } entry
                    || entry.Length > remaining) continue;
                remaining -= (int)entry.Length;
                var data = new byte[entry.Length];
                using (var input = entry.Open()) input.ReadExactly(data);
                yield return (slot, name, data);
                break;
            }
    }

    public static SkinSounds Open(string package, CancellationToken token)
    {
        var samples = new SkinSounds();
        try
        {
            using var zip = ZipFile.OpenRead(package);
            foreach (var (slot, name, data) in Read(zip, token))
            {
                samples.folder ??= Directory.CreateTempSubdirectory("neko-hit-");
                string target = Path.Combine(samples.folder.FullName, name);
                File.WriteAllBytes(target, data);
                samples.files.Add(slot, target);
            }
            return samples;
        }
        catch
        {
            samples.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        folder?.Delete(recursive: true);
        folder = null;
    }
}
