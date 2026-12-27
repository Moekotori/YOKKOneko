using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using static Checks;

static class CatalogChecks
{
    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("yokko-courses-");
        try
        {
            int id = 0;
            void Write(string title, string rank, int keys = 4, int parts = 1, string audio = "a.wav", string tags = "")
            {
                File.WriteAllBytes(Path.Combine(temp.FullName, audio), []);
                using var file = File.CreateText(Path.Combine(temp.FullName, $"chart-{id++}.osu"));
                file.WriteLine($"""
                    osu file format v14
                    [General]
                    Mode: 3
                    AudioFilename: {audio}
                    [Metadata]
                    Title: {title}
                    Artist: Various Artists
                    Creator: Dan
                    Version: {rank}
                    Tags: {tags}
                    [Difficulty]
                    CircleSize: {keys}
                    OverallDifficulty: 8
                    [Events]
                    0,0,"jacket.png",0,0
                    """);
                for (int i = 1; i < parts; i++)
                    file.WriteLine($"{(i % 2 == 1 ? "Break" : "2")},{i * 10000 - 1700},{i * 10000 + 700}");
                file.WriteLine("[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]");
                for (int p = 0; p < parts; p++)
                    for (int i = 0; i <= 70; i++)
                        file.WriteLine($"{64 + 128 * (i % 4)},192,{1000 + 10000 * p + 100 * i},1,0,0:0:0:0:");
            }
            Write("Dancing", "Marathon", parts: 4);
            Write("Dan ~ REFORM ~ 1st Pack", "6th (Marathon)", parts: 4);
            Write("Dan ~ REFORM ~ 2nd Pack", "6th (Marathon)", parts: 4);
            Write("Dan ~ REFORM ~ 2nd Pack", "6th practice", parts: 4);
            Write("Moon 4K Dan", "6th", parts: 1);
            Write("段位", "六段", keys: 5, parts: 3);
            Write("夜行段位", "七段", 7, 3, tags: "pass 93% songs=晨风|晚霞|冬夜");
            Write("Dan: Celestial -Intermediate I-", "Play #First", audio: "int_0.wav");
            Write("Dan: Celestial -Intermediate I-", "Play #Retry", audio: "int_0.wav");
            Write("Dan: Celestial -Intermediate I-", "Play #Last", audio: "int_2.wav");
            Write("Moon Dan", "Stage 1 - Sea", audio: "s1.wav");
            Write("Moon Dan", "Stage 2 - Sky", audio: "s2.wav");
            Write("Same Dan", "Stage 1 - Easy");
            Write("Same Dan", "Stage 2 - Hard");
            var charts = new SongIndex(await ChartScanner.ScanAsync(temp.FullName)).Charts;
            var cache = new DanDirectoryCache();
            var directory = await cache.OpenAsync(charts, JudgeStyle.OsuStable, false, default);
            Check(ReferenceEquals(directory, await cache.OpenAsync(charts, JudgeStyle.OsuStable, false, default)),
                "unchanged library reuses the completed directory");
            Check(!ReferenceEquals(directory, await cache.OpenAsync([.. charts], JudgeStyle.OsuStable, false, default)),
                "refresh invalidates catalog positions");
            Check((await cache.OpenAsync(charts, JudgeStyle.OsuLazer, false, default)).Entries
                .Single(e => e.Rules.Family == DanFamily.Celestial).Rules.Target == 9600, "changed judge invalidates cached rules");
            var entries = directory.Entries;
            Check(entries.Length == 5, "unexpected courses: " + string.Join(", ", entries.Select(e => e.Name)));
            var ranked = entries.Where(e => e.Rules.Family == DanFamily.Reform).ToArray();
            Check(ranked.Length == 2 && ranked[0].Songs[2].Title == "SOS" &&
                ranked[1].Songs[2].Title.Contains("Poison"), "same rank, distinct packs");
            Check(directory.Search("晚霞", 7).Length == 1 && directory.Search("晚霞", 4).Length == 0 &&
                directory.Search("晚霞", 7, "REFORM").Length == 0, "song and mode filtering");
            var unknown = entries.Single(e => e.Keys == 7);
            Check(unknown.Rules.Target == 9300 && unknown.Songs.Length == 3 && unknown.Songs[2].Title == "冬夜" &&
                unknown.Songs[0].Rest.StartMs == 8300 && unknown.Songs[1].Rest.StartMs == 18300, "authored breaks after background");
            Check(entries.Single(e => e.Name == "Moon Dan").Songs.Select(s => s.Title).SequenceEqual(["Sea", "Sky"]),
                "numbered independent songs in order");
            var history = new SongHistory(temp.FullName);
            var progress = new DanProgress(directory, history);
            var range = progress.Start(unknown, 1, true, ManiaModSet.Empty).Practice!;
            var notes = PlayFiles.ReadNotes(charts[unknown.Tracks[0].Index], default);
            Check(DanMarathons.ForResults(charts[unknown.Tracks[0].Index], notes, default).SequenceEqual(unknown.Songs),
                "ordinary launch uses the same titles and boundaries as the 7K challenge");
            foreach (var chart in charts.Where(c => c.Metadata.Title == "Dancing" || c.Metadata.Difficulty.Contains("practice")))
                Check(DanMarathons.ForResults(chart, PlayFiles.ReadNotes(chart, default), default).Length == 0,
                    "ordinary multi-break chart and practice pack stay out of dan results");
            var slice = range.Slice(notes);
            Check(slice.Count == 71 && slice.StartMs == 11000 && slice.EndMs == 18000, "single practice slice");
            Check(unknown.PreviewRange(1, 23000) == (11000, 18000), "marathon preview follows the selected song");
            var cel = entries.Single(e => e.Rules.Family == DanFamily.Celestial);
            Check(cel.PreviewRange(1, 2500) == (2500, 8000) && cel.PreviewRange(1, 9000) == (0, 8000),
                "independent previews use valid chart cues");
            Check(cel.Rules.Required == 3 && cel.Tracks.Length == 2 && cel.Tracks[1].Number == 3, "missing and duplicate slots");
            var score = new LocalScore(SongHistory.Identity(charts[cel.Tracks[0].Index]), 990000, .99, 71, 123, "");
            history.Record(score);
            Check(progress.Read(cel).Passed == 0, "ordinary score cannot unlock a rank");
            history.Record(score with { DanClear = cel.Rules.ClearKey });
            history.Record(score with { DanClear = cel.Rules.ClearKey, Played = 456 });
            var start = progress.Start(cel, 1, false, ManiaModSet.Empty);
            Check(start.Challenge.PassedOthers == 1 && start.Challenge.Track == 3 &&
                progress.Read(cel).Next == 1 && start.Practice == null, "independent credit once");
            var practice = progress.Start(cel, 1, true, ManiaModSet.Empty);
            Check(practice.Index == cel.Tracks[1].Index && practice.Practice is { StartMs: 0, Loop: false } single &&
                single.Slice(PlayFiles.ReadNotes(charts[practice.Index], default)).Count == cel.Songs[1].Notes,
                "practice the selected independent chart without using its neighbours' times");
            await history.FlushAsync();
            var reloaded = new DanProgress(directory, new SongHistory(temp.FullName));
            Check(reloaded.Read(cel).Passed == 1, "eligible completion survives restart");
        }
        finally { temp.Delete(true); }
    }
}
