using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class SimfileLayoutChecks
{
    public static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("yokko-sm-");
        try
        {
            string At(string name) => Path.Combine(root.FullName, name);
            File.WriteAllText(At("song.ogg"), "track");
            File.WriteAllText(At("sample.wav"), "preview");
            File.WriteAllText(At("set.ssc"), """
                #TITLE:Steps;#BPMS:0=120;#MUSIC:song.ogg;#PREVIEW:sample.wav;#SAMPLESTART:50;
                #NOTEDATA:;#STEPSTYPE:lights-cabinet;#NOTES:10000000;
                #NOTEDATA:;#STEPSTYPE:dance-solo;#NOTES:000001;
                #NOTEDATA:;#STEPSTYPE:dance-double;#OFFSET:-0.125;#NOTES:
                10000002
                01{boost,reverse:1}000000,
                00000003;
                #NOTEDATA:;#STEPSTYPE:pump-double;#NOTES:0000000001;
                #NOTEDATA:;#STEPSTYPE:dance-routine;#NOTES:
                20000000
                30000000
                &
                00000001
                00000010
                00000000
                00000001;
                """);
            File.WriteAllText(At("sounds.sm"), """
                #TITLE:Samples;#BPMS:0=120;#KEYSOUNDS:sample.ogg;
                #NOTES2:pump-single::Hard:8:0:
                K[0]0000
                00001[0];
                """);
            var scan = await ChartScanner.ScanAsync(root.FullName);
            var index = new SongIndex(await ChartScanner.ScanAsync(root.FullName, scan));
            var history = new SongHistory(root.FullName);
            if (scan.Issues.Count != 0 || index.Charts.Length != 5 ||
                index.Query("format=StepMania 8K", 0, SongShelf.All, SongOrder.Title, history).Single().Charts.Length != 2 ||
                index.Query("StepMania 10K", 0, SongShelf.All, SongOrder.Title, history).Single().Charts.Length != 1)
                throw new Exception("StepMania scan, cache and search");
            foreach (var item in index.Charts)
            {
                using var files = PlayFiles.Open(item, default);
                var chart = files.Chart;
                if (chart.Keys != item.Metadata.Keys || chart.Count != item.Metadata.NoteCount)
                    throw new Exception("Simfile layout changed on open");
                if (chart.Keys == 5)
                {
                    if (files.AudioPath != At("sample.wav") || chart.Samples.Cues.Length != 1 ||
                        chart.Lane(4)[0].Sample.Layer == 0) throw new Exception("Standalone keysounds");
                }
                else if (TrackFiles.PreviewSource(item) != item.Preview || TrackFiles.PreviewStart(item, 0) != 0 ||
                         files.AudioPath != At("song.ogg")) throw new Exception("Separate preview and music");
                if (item.Metadata.DifficultyIndex == 2 &&
                    (chart.Lane(7)[0] is not { StartMs: 125, EndMs: 2125 } || chart.Lane(1)[0].StartMs != 1125))
                    throw new Exception("Double hold across measures");
                if (item.Metadata.DifficultyIndex == 4 && (chart.Count != 4 || chart.Lane(7)[1].StartMs != 1500))
                    throw new Exception("Routine player timelines");
                FormatChecks.Replay(chart);
            }
            for (int keys = 1; keys <= ChartMetadata.MaxManiaKeys; keys++)
            {
                var data = Encoding.UTF8.GetBytes($"#BPMS:0=150;#NOTES:custom::Hard:5:0:{new string('0', keys - 1)}1;");
                var chart = ChartReader.ReadPlayable(data, ".sm");
                if (chart.Keys != keys || chart.Lane(keys - 1).Length != 1) throw new Exception($"SM {keys}K");
            }
            Console.WriteLine("StepMania layout, keysound, preview and replay checks passed");
        }
        finally { root.Delete(true); }
    }
}
