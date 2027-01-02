using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class StudyChecks
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("study: " + name);
    }

    public static async Task Run()
    {
        Study();
        Density();
        Rests();
        Profile();
        var folder = Directory.CreateTempSubdirectory("neko-study-");
        try { await CacheAndRace(folder.FullName); }
        finally { folder.Delete(true); }
        Console.WriteLine("Replay simulation, score race, chart profile, skills and playable cache passed");
    }

    private static void Study()
    {
        var chart = new PlayChart(4, [new(0, 100, 500), new(1, 800, 800), new(2, 800, 800)])
            { ReplayOffsetMs = 50 };
        PlayInput[] events = [new(145, 0, true), new(300, 0, false) { RegripCode = 2 }, new(545, 0, false),
            new(845, 1, true), new(845, 2, true), new(861, 2, false), new(861, 1, false)];
        var original = new JudgementProfile { JudgeTails = true };
        var replay = new PlayReplay(ChartFormat.OsuMania, "chart", "", 4, original, ManiaModSet.Empty, events, true);
        var study = new ReplayStudy(chart, replay);
        var before = study.Evaluate(original, 0);
        var adjusted = study.Evaluate(original, 45);
        Check(adjusted.Score > before.Score && adjusted.Result.Miss == 0 && adjusted.Analysis!.MedianMs == 0,
            "signed correction including LN resume");
        var alternate = study.Select(JudgeStyle.OsuLazer, new(5), false);
        Check(!alternate.JudgeTails && alternate.Style == JudgeStyle.OsuLazer, "style selection");
        _ = study.Evaluate(alternate, -20);
        Check(study.Evaluate(original, 0).Result == before.Result && replay.Inputs.SequenceEqual(events),
            "simulation left original unchanged");
        var timeline = study.Race(before.Score)!;
        Check(timeline != null && timeline.At(144.99) == 0 && timeline.At(845) == before.Score &&
            timeline.At(844) < before.Score && timeline.At(900) == timeline.At(845) &&
            timeline.At(0) == 0 && study.Race(before.Score - 1) == null, "PB edge lookup and final validation");
        var external = new PlayReplay(ChartFormat.OsuMania, "chart", "", 4, original, ManiaModSet.Empty,
            events.Where(x => x.RegripCode == 0).Select(x => x with { TimeMs = x.TimeMs - 50 }).ToArray());
        Check(new ReplayStudy(chart, external).Evaluate(original, 0).Result == before.Result, "foreign replay origin");
        var cancelled = new CancellationToken(true);
        try { study.Evaluate(original, 0, cancelled); throw new Exception("cancel ignored"); }
        catch (OperationCanceledException) { }
    }

    private static void Density()
    {
        var timing = new ChartTiming([new(0, 500)], [new(1, [new(820, 0), new(850, -2), new(860, 1)])]);
        var chart = new PlayChart(7, [new(0, 100, 1200), new(1, 200, 200), new(2, 300, 300) { Kind = NoteKind.Mine },
            new(5, 1800, 1800) { Kind = NoteKind.Lift }], timing);
        var p = ChartProgress.Build(chart, ManiaModSet.Empty, 2000);
        Check(p.Press.SequenceEqual([2f, 0f]) && p.Release.SequenceEqual([0f, 2f]), "heads, tails, lifts and mines");
        Check(p.LowSpeed[0] == -2 && p.HighSpeed[0] == 1 && p.LowSpeed[1] == 1, "short reverse in a wide bin");
        var locked = ChartProgress.Build(chart, new([ManiaModId.ConstantSpeed]), 2000);
        Check(locked.HighSpeed.Length == 0 && locked.LowSpeed.Length == 0, "constant speed hides SV");
        Check(ChartProgress.Build(chart, ManiaModSet.Empty, 5000000).Press.Length == 512, "bounded bins");
    }

    private static void Rests()
    {
        var chart = new PlayChart(4, [new(0, 3000, 7800), new(1, 3000, 3000), new(2, 5000, 6000),
            new(1, 8200, 8200), new(2, 9000, 9000) { Kind = NoteKind.Mine },
            new(3, 10200, 10200) { Kind = NoteKind.Lift }, new(1, 11400, 11400),
            new(2, 13399, 13399), new(3, 18400, 18400)])
        {
            Breaks = [new(10500, 11200), new(6100, 7700), new(13000, 14200)]
        };
        var mods = new ManiaModSet([ManiaModId.ConstantSpeed, ManiaModId.Mirror, ManiaModId.DoubleTime]);
        var arranged = ManiaBeatmapModTransformer.Apply(chart, mods);
        var rests = ChartProgress.Build(arranged, mods, 40000).Rests;
        Check(rests.SequenceEqual([new ChartBreak(8201, 10200), new(10500, 11200), new(13400, 18400)]),
            "gaps follow all tails, preserve valid markers and ignore padding, mines and overlapping markers");
        for (int i = 0; i < rests.Length; i++)
        {
            int end = i + 1 < rests.Length ? rests[i + 1].StartMs : chart.EndMs + 1;
            Check(new PracticeRange(rests[i].EndMs, end, false).Slice(arranged).Count > 0,
                "the section following each rest is playable");
        }
        var sparse = new PlayChart(4, Enumerable.Range(0, 600).Select(i => new Note(1, i * 2500, i * 2500)));
        Check(ChartProgress.Build(sparse, ManiaModSet.Empty, 0).Rests.Length == 512, "bounded rest list");
    }

    private static void Profile()
    {
        LocalScore Sample(int i) => new("c" + i % 3, 900000, .9, 120, i, "")
        {
            StarSystem = StarAlgorithm.Sunny, Keys = 4, Difficulty = i < 10 ? 4 : 2,
            Pattern = i < 10 ? PatternSkill.Stream : PatternSkill.Jack, HoldRatio = i < 10 ? 0 : .6
        };
        var rows = Enumerable.Range(0, 20).Select(Sample).ToList();
        rows.Add(Sample(22) with { Keys = 7, Pattern = PatternSkill.Handstream, HoldRatio = 0 });
        rows.Add(Sample(23) with { Pattern = null });
        rows.Add(Sample(24) with { StarSystem = StarAlgorithm.Neko });
        var stats = SkillStats.Read(rows, 4, StarAlgorithm.Sunny);
        Check(stats.Length == 3 && stats[0].Name == "Stream" && stats[0].Highlight == 1 &&
            Math.Abs(stats[0].Rating - 3.24) < .001 && stats[0].Trend.Length == 10 &&
            stats[^1].Highlight == -1 && stats[^2].Highlight == -1 && stats.All(x => x.Plays == 10 && x.Charts == 3), "per-pattern strength");
        Check(SkillStats.Read(rows, 7, StarAlgorithm.Sunny) is [{ Name: "Bracketing", Highlight: 0 }],
            "separate 7K and insufficient sample");
    }

    private static async Task CacheAndRace(string directory)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
        var index = new SongIndex(await ChartScanner.ScanAsync(path));
        int id = Array.FindIndex(index.Charts, c => c.Metadata.PlayKeys == 4);
        var entry = index.Charts[id];
        var mods = new ManiaModSet([ManiaModId.Mirror]);
        var ratings = new SongStars(index, new StarCache(directory), StarAlgorithm.Sunny, mods, false);
        var analysis = ratings.AnalyzePreview(id, 0, default);
        Check(ratings.PatternFor(id) == analysis.Pattern && analysis.Progress != null, "selected pattern retained");
        ratings.Resolve(id, default);
        var preview = ratings.Prepare(id, default);
        Check(ReferenceEquals(preview, ratings.Prepare(id, default)) && ratings.Get(id) != null, "repeated preview");
        var raw = PlayFiles.ReadNotes(entry, default);
        var full = ratings.Prepare(id, default, raw);
        var expected = ManiaBeatmapModTransformer.Apply(raw, mods);
        for (int key = 0; key < full.Keys; key++)
            Check(full.Lane(key).SequenceEqual(expected.Lane(key)) && full.Lane(key) == preview.Lane(key),
                "cached lanes reused for launch without mirroring twice");
        var profile = new JudgementProfile();
        var inputs = ManiaBeatmapModTransformer.AutoInputs(full, mods, profile);
        string keyId = SongHistory.Identity(entry);
        var store = new ReplayStore(directory);
        var replayId = store.Save(keyId, entry.Metadata.Format, 4, 0, profile, mods, inputs);
        var replay = store.Open(replayId, keyId, entry.Metadata.Format, 4).Replay;
        var perfect = new ReplayStudy(full, replay).Evaluate(profile, 0);
        var pb = new LocalScore(keyId, perfect.Score, 1, 42, 123, "MR")
        {
            Fingerprint = mods.Fingerprint, JudgementFingerprint = perfect.Rules.Fingerprint, Keys = 4, ReplayId = replayId
        };
        var other = pb with { Score = pb.Score + 1, Keys = 7 };
        Check(PersonalBest.Find([other, pb], mods.Fingerprint, perfect.Rules.Fingerprint, 4) == pb, "PB layout");
        Check(PersonalBest.Load(pb, store, entry, full, mods, profile, default)?.At(full.EndMs + 1000) == pb.Score,
            "rebuild a persisted PB");
        Check(PersonalBest.Load(pb, store, entry, full, ManiaModSet.Empty, profile, default) == null, "mismatched Mods");
        var ramp = new ManiaModSet([ManiaModId.WindUp]);
        var rampInputs = ManiaBeatmapModTransformer.AutoInputs(raw, ramp, profile);
        var rampId = store.Save(keyId, entry.Metadata.Format, 4, 0, profile, ramp, rampInputs);
        var run = new ReplayStudy(raw, store.Open(rampId, keyId, entry.Metadata.Format, 4).Replay).Evaluate(profile, 0);
        var rampBest = pb with { ReplayId = rampId, Score = run.Score,
            Fingerprint = ramp.Fingerprint, JudgementFingerprint = run.Rules.Fingerprint };
        Check(PersonalBest.Load(rampBest, store, entry, raw, ramp, profile, default)?.At(raw.EndMs + 1000) == run.Score,
            "a ramp still compares at equal chart times");
        var history = new SongHistory(directory);
        var previous = pb with { StarSystem = StarAlgorithm.Sunny, Difficulty = 1,
            Configuration = ManiaModConfigurationCodec.Capture(mods) };
        history.Record(previous);
        await history.FlushAsync();
        var enriched = PatternHistory.Resolve(new SongHistory(directory).All, index.Charts, StarAlgorithm.Sunny, null, default);
        Check(enriched is [{ Pattern: not null }] && history.All.Single().Pattern == null, "bounded read-only backfill");
    }
}
