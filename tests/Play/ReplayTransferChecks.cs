using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class ReplayTransferChecks
{
    public static void Run()
    {
        var root = Directory.CreateTempSubdirectory("neko-transfer-");
        try
        {
            var store = new ReplayStore(root.FullName);
            var archive = new ArchiveTransfer(root.FullName);
            var mods = new ModSelection();
            mods.SetExactRate(1.237);
            PlayInput[] edges = [new(122.75, 0, true), new(132.25, 0, false)];
            var id = store.Save("key", ChartFormat.OsuMania, 4, 5, JudgementProfile.Default, mods.Active,
                edges, stoppedAtMs: 136.875);
            var destination = Path.Combine(root.FullName, "out");
            string path = store.Export(id, destination);
            if (path == store.Export(id, destination)) throw new Exception("overwritten");
            using var source = File.OpenRead(path);
            var trace = NekoReplay.Read(source);
            var copy = new ModSelection();
            var preset = ModSelection.Preset(ManiaModConfigurationCodec.Capture(trace.Mods));
            if (trace.StoppedAtMs != 136.875 || !trace.Inputs.SequenceEqual(edges) ||
                !copy.ApplyPreset(preset) || copy.Current.Fingerprint != mods.Current.Fingerprint)
                throw new Exception("transfer changed the recording");
            string file = Path.Combine(root.CreateSubdirectory("imported-replays").FullName, new string('a', 64) + ".ynr");
            File.Copy(path, file);
            if (!archive.Read(file).Header.Failed || !File.Exists(archive.Export(file, destination)))
                throw new Exception("archive transfer");
            try { archive.Read(path); throw new Exception("foreign path accepted"); }
            catch (InvalidDataException) { }
            Console.WriteLine("Replay export, failed take, archive boundary and exact rate passed");
        }
        finally { root.Delete(true); }
    }
}
