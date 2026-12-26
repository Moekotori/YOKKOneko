using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Release;
using YokkoNeko.Updates;

if (args.Length != 5 || !OperatingSystem.IsWindows())
    throw new ArgumentException("Expected Windows export, installer, version, notes file and output directory.");
var (root, installer, version, notes, destination) = (args[0], args[1], args[2], args[3], args[4]);
ReleaseManifest.ParseVersion(version);
using var key = CngKey.Open("YokkoNeko.Windows.Release.v1");
using var signer = new ECDsaCng(key);
Directory.CreateDirectory(destination);
var names = new[] { ReleaseManifest.Game, ReleaseManifest.Resources, ReleaseManifest.Installer }
    .Concat(Directory.EnumerateFiles(Path.Combine(root, ReleaseManifest.Data), "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).Order(StringComparer.Ordinal));
string Source(string name) => name == ReleaseManifest.Installer ? installer : Path.Combine(root, name);
var files = new List<GameFile>();
var packPath = Path.Combine(destination, "windows.bin");
using (var output = File.Create(packPath))
{
    var writer = new BlockWriter(output);
    foreach (var name in names)
    {
        using var input = File.OpenRead(Source(name));
        files.Add(writer.Pack(name, input));
    }
}
using var pack = File.OpenRead(packPath);
var release = new ReleaseManifest(1, version, File.ReadAllText(notes).Trim(),
    Convert.ToHexString(SHA256.HashData(pack)), files.ToArray());
var manifest = SignedRelease.Sign(release, signer);
SignedRelease.Verify(manifest);
var index = Path.Combine(destination, ReleaseManifest.Name);
File.WriteAllBytes(index, manifest);
using var zip = ZipFile.Open(Path.Combine(destination, $"YOKKO-Neko-Windows-x64-v{version}.zip"), ZipArchiveMode.Create);
foreach (var file in files)
{
    var path = Source(file.Path);
    if (!ReleaseManifest.Matches(path, file.Sha256)) throw new IOException("Export changed while packaging.");
    zip.CreateEntryFromFile(path, file.Path, CompressionLevel.Fastest);
}
zip.CreateEntryFromFile(index, ReleaseManifest.Name);
Console.WriteLine($"v{version}: {files.Count} signed files, {files.Sum(f => f.Blocks.Length)} blocks, {pack.Length} bytes.");
