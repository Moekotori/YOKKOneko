using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class SuggestionChecks
{
    private static void Check(bool ok, string step)
    {
        if (!ok) throw new Exception(step);
    }

    public static async Task Run()
    {
        foreach (var mod in OsuManiaModParityCatalog.NativeMania.Concat(OsuManiaModParityCatalog.Drills))
        {
            var selection = new ModSelection();
            selection.Toggle(mod.Key);
            var copy = new ModSelection();
            Check(copy.ApplyPreset(selection.CapturePreset()) && copy.Current.Fingerprint == selection.Current.Fingerprint,
                "Preset " + mod.Key);
            Check(!copy.ApplyPreset("{}") && copy.Current.Fingerprint == selection.Current.Fingerprint, "Bad preset");
        }
        var folder = Directory.CreateTempSubdirectory("neko-picks-");
        try
        {
            var history = new SongHistory(folder.FullName);
            history.RecordAttempt("a", 4, 1510, false);
            history.RecordAttempt("a", 4, 1750, true);
            history.RecordAttempt("a", 4, 1980, true);
            history.RecordAttempt("a", 7, 1950, true);
            await history.FlushAsync();
            var study = SectionStudy.Build(new PlayChart(4, [new(0, 1000, 1000), new(2, 2000, 2000)]), ManiaModSet.Empty);
            var heat = new SongHistory(folder.FullName).Attempts.Project("a", study);
            Check(heat[1] == new AttemptHeat.Counts(2, 1) && heat[0] == default && !history.All.Any(), "Attempt persistence");
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "silent.wav"), [0]);
            for (int i = 0; i < 4; i++)
            {
                string json = """{"meta":{"mode":0,"audio":"silent.wav","mode_ext":{"column":KEYS},"version":"ID","song":{"title":"Test ID","artist":"Fixture"}},"time":[{"beat":[0,0,1],"bpm":120}],"note":[{"beat":[1,0,1],"column":0,"endbeat":[2,0,1]},{"beat":[3,0,1],"column":1,"endbeat":[4,0,1]}]}""";
                await File.WriteAllTextAsync(Path.Combine(folder.FullName, i + ".mc"),
                    json.Replace("KEYS", i == 3 ? "7" : "4").Replace("ID", i.ToString()));
            }
            var index = new SongIndex(await ChartScanner.ScanAsync(folder.FullName));
            var stars = new SongStars(index, new StarCache(folder.FullName), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            int[] ids = Enumerable.Range(0, index.Charts.Length).Where(i => index.Charts[i].Metadata.Keys == 4).ToArray();
            var group = new SongGroup(0, "pool", Enumerable.Range(0, 4).ToArray());
            var scores = Enumerable.Range(0, 8).Select(i => new LocalScore(i < 4 ? "other" + i :
                SongHistory.Identity(index.Charts[ids[i % 2]]), 900000, i % 2 == 0 ? .91 : .99, 42, i, "")
            {
                Keys = 4, FixedRate = 1.15, Difficulty = i < 4 ? 5 : 2, StarSystem = StarAlgorithm.Osu,
                Pattern = i < 4 ? PatternSkill.Stream : PatternSkill.Jack, HoldRatio = i < 4 ? 0 : 1
            }).ToArray();
            var picks = new SongSuggestions(index.Charts, [group], stars, scores).Read(ids[0], default);
            Check(picks.Length == 3 && picks.All(p => ids.Contains(p.Index)), "Layout filter");
            Check(picks.Any(p => p.Reason == "weak") &&
                Math.Abs(picks.Single(p => p.Index == ids[0]).Rate - 1.10) < 1e-6 &&
                Math.Abs(picks.Single(p => p.Index == ids[1]).Rate - 1.20) < 1e-6, "Weak patterns and rates");
            Check(new SongSuggestions(index.Charts, [group], stars, []).Read(ids[0], default)
                .All(p => p.Reason == "discover" && p.Rate == 1), "Cold start");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("Mod snapshots, attempt heat, layout, history and suggested rates passed");
    }
}
