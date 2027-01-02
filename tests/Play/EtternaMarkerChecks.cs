using System.IO.Compression;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class EtternaMarkerChecks
{
    public static void Run(DirectoryInfo root, ReplayStore store, string destination)
    {
        string folder = root.CreateSubdirectory("markers").FullName;
        File.WriteAllBytes(Path.Combine(folder, "sample.ogg"), [0]);
        File.WriteAllText(Path.Combine(folder, "sample.sm"), """
            #TITLE:Markers;#MUSIC:sample.ogg;#OFFSET:-0.1;#BPMS:0=120;
            #NOTES:dance-single::Hard:5::
            2422
            0000
            0000
            3333
            ,
            M0MM
            0000
            0000
            0000;
            """);
        var entry = ChartScanner.ScanAsync(folder).GetAwaiter().GetResult().Charts.Single();
        var rules = JudgementProfile.Preset(JudgeStyle.Etterna);
        void Check(PlayInput[] edges, bool mines, bool mirror, params string[] expected)
        {
            var mods = mirror ? new ManiaModSet([ManiaModId.Mirror]) : ManiaModSet.Empty;
            string id = store.Save(SongHistory.Identity(entry), ChartFormat.Etterna, 4, 0,
                rules with { MinesEnabled = mines }, mods, edges);
            string path = store.Export(id, destination, "ettr", entry);
            using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
            using var data = new StreamReader(gzip);
            var lines = data.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (!lines.Skip(1 + edges.Length).SequenceEqual(expected))
                throw new Exception("Unexpected Etterna InputData markers: " + string.Join(" / ", lines));
            var replay = ReplayFiles.Open(path, [entry], 0, default).Replay;
            if (replay.Inputs.Length != edges.Length || replay.Profile.MinesEnabled != mines)
                throw new Exception("Markers changed the input stream");
        }

        // 100 ms beat zero. The roll expires at 600 ms, the hold at 850 ms.
        // A missed hold gets a tail marker, an uninterrupted hold hits the later mine.
        PlayInput[] early = [new(100, 0, true), new(100, 1, true), new(100, 3, true), new(600, 0, false)];
        Check(early, true, false, "H 48 1 1", "H 72 0", "H 144 2", "M 192 3", "X 2 0 2 0");
        Check(early, false, false, "H 48 1 1", "H 72 0", "H 144 2", "X 2 0 2 0");
        // Mirror. Regrip before the hold expires, release after its tail and strike a mine early.
        Check([new(100, 3, true), new(100, 2, true), new(100, 0, true), new(600, 3, false),
                new(800, 3, true), new(1650, 3, false), new(1650, 0, false), new(2050, 3, true)],
            true, true, "H 48 2 1", "H 144 1", "M 192 3", "X 1 0 2 0");
    }
}
