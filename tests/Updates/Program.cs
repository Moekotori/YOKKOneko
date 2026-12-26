using System.Security.Cryptography;
using YokkoNeko.Release;
using YokkoNeko.Updates;
using static YokkoNeko.Updates.ReleaseManifest;

if (args is [string oldZip, string newAssets])
{
    await PackageCheck.Run(oldZip, newAssets);
    return;
}

using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var pub = key.ExportSubjectPublicKeyInfo();
var paths = new InstallPaths(Directory.CreateTempSubdirectory("neko-update-").FullName);
var token = CancellationToken.None;
try
{
    var old = new byte[4 * 1024 * 1024];
    new Random(77).NextBytes(old);
    var changed = old[..300000].Concat("insert"u8.ToArray()).Concat(old[300000..]).ToArray();
    var previous = Make("1.0.0", old, true);
    var target = Make("1.2.0", changed, false);
    File.WriteAllBytes(paths.Live(Name), previous.Signed);
    var host = new ReleaseHost(target.Signed, target.Pack) { Truncate = true };
    using var http = new HttpClient(host);
    var source = new ReleaseSource(http, pub);
    var staging = new UpdateStaging(paths, source);
    var installer = new InstallTransaction(paths, pub);
    var update = await source.Check(paths, token) ?? throw new Exception("No update.");
    Assert(host.Requests[0].Host == "github.com" && host.Requests[0].AbsolutePath.EndsWith("latest/download/windows.json"));
    Assert(update.DownloadBytes > 0 && update.DownloadBytes < changed.Length / 2);
    File.WriteAllText(paths.Live(Data + "player.txt"), "keep");
    await staging.Prepare(update, (_, _) => { }, token);
    Assert(host.UsedMirror && host.Resumed && host.Transferred == update.DownloadBytes);
    Assert(File.ReadAllBytes(paths.Staged(Resources)).SequenceEqual(changed));
    Console.WriteLine($"1.0.0 -> 1.2.0: {host.Transferred} of {target.Pack.Length} bytes, GitHub -> mirror resume OK");

    File.AppendAllText(paths.Staged(Resources), "tampered");
    try { installer.Apply(() => { }); throw new Exception("Tampered staging accepted."); }
    catch (InvalidDataException) { }
    Assert(File.ReadAllBytes(paths.Live(Resources)).SequenceEqual(old));
    await staging.Prepare(update, (_, _) => { }, token);
    Assert(host.Transferred == update.DownloadBytes);
    try { installer.Apply(() => throw new ApplicationException()); throw new Exception("Startup failure ignored."); }
    catch (ApplicationException) { }
    Assert(File.ReadAllBytes(paths.Live(Resources)).SequenceEqual(old));
    Assert(File.Exists(paths.Live(Data + "old.dll")) && !File.Exists(paths.Live(Data + "new.dll")));
    Assert(File.ReadAllBytes(paths.Live(Name)).SequenceEqual(previous.Signed));
    Assert(File.ReadAllText(paths.Live(Data + "player.txt")) == "keep");
    Console.WriteLine("Cache reuse, tampered staging, startup rollback, unmanaged file preservation OK");

    host.BreakPrimaryIndex = true;
    Assert(await source.Check(paths, token) != null && host.Requests[^1].Host == "echonagi.com");
    host.BreakPrimaryIndex = false;
    File.WriteAllText(paths.Live(Game), "damaged local file");
    host.CorruptData = true;
    try { await staging.Prepare(update, (_, _) => { }, token); throw new Exception("Bad block accepted."); }
    catch (InvalidDataException) { }
    Assert(!File.Exists(paths.Staged(Name)));
    host.CorruptData = false;
    await staging.Prepare(update, (_, _) => { }, token);
    installer.Apply(() => Assert(File.ReadAllBytes(paths.Live(Resources)).SequenceEqual(changed)));
    Assert(File.ReadAllText(paths.Live(Game)) == "game" && !File.Exists(paths.Live(Data + "old.dll")));
    Assert(File.Exists(paths.Live(Data + "new.dll")) && File.Exists(paths.Live(Data + "player.txt")));
    Assert(await source.Check(paths, token) == null);
    host.Manifest = previous.Signed;
    Assert(await source.Check(paths, token) == null);
    using var wrong = ECDsa.Create();
    try { SignedRelease.Verify(target.Signed, wrong.ExportSubjectPublicKeyInfo()); throw new Exception("Wrong signer."); }
    catch (CryptographicException) { }
    var unsafeFile = update.Target.Files[0] with { Path = Data + "../outside" };
    try { (update.Target with { Files = [unsafeFile, .. update.Target.Files] }).Validate(); throw new Exception("Traversal."); }
    catch (InvalidDataException) { }
    Console.WriteLine("Bad manifest fallback, corrupt block refusal, repair, obsolete files, downgrade and path checks OK");
}
finally { Directory.Delete(paths.Root, true); }

(byte[] Signed, byte[] Pack) Make(string version, byte[] pck, bool install)
{
    using var bundle = new MemoryStream();
    var writer = new BlockWriter(bundle);
    GameFile Add(string name, byte[] data)
    {
        if (install)
        {
            InstallPaths.EnsureParent(paths.Live(name));
            File.WriteAllBytes(paths.Live(name), data);
        }
        return writer.Pack(name, new MemoryStream(data));
    }
    GameFile[] files = [
        Add(Game, "game"u8.ToArray()), Add(Resources, pck), Add(Installer, "updater"u8.ToArray()),
        Add(Data + "YokkoNeko.dll", "dll"u8.ToArray()),
        Add(Data + (install ? "old.dll" : "new.dll"), "rename"u8.ToArray())
    ];
    var pack = bundle.ToArray();
    return (SignedRelease.Sign(new(1, version, "test", Hash(pack), files), key), pack);
}

static void Assert(bool success, [System.Runtime.CompilerServices.CallerArgumentExpression("success")] string? expr = null)
{
    if (!success) throw new Exception(expr);
}
