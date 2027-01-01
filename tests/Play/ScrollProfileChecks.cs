using System.Text;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class ScrollProfileChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("SV: " + label);
    }

    private const string Zoom = """
        Mode: Keys4
        Title: Test
        AudioFile: sample.ogg
        DifficultyName: Zoom
        TimingPoints: [{Bpm: 120}]
        ScrollSpeedFactors:
        - {Multiplier: 1}
        - {StartTime: 2000, Multiplier: -1}
        - {StartTime: 2000, Multiplier: 3}
        HitObjects:
        - {Lane: 1, StartTime: 200, EndTime: 3000}
        - {Lane: 2, StartTime: 1000}
        """;

    private const string Steady = """
        Mode: Keys4
        Title: Test
        AudioFile: sample.ogg
        DifficultyName: Steady
        BPMDoesNotAffectScrollVelocity: true
        InitialScrollVelocity: 1
        TimingPoints: [{Bpm: 120}, {StartTime: 500, Bpm: 200}]
        SliderVelocities: [{StartTime: 200, Multiplier: -1}, {StartTime: 200, Multiplier: 1}]
        TimingGroups:
          Unused: {InitialScrollVelocity: -5}
          Early: {InitialScrollVelocity: 1, ScrollVelocities: [{StartTime: 500, Multiplier: 4}]}
        HitObjects: [{Lane: 1, StartTime: 300, TimingGroup: Early}, {Lane: 2, StartTime: 2000}]
        """;

    public static async Task Run()
    {
        CatalogThresholds();
        static PlayChart Read(string text) => ChartReader.ReadPlayable(Encoding.UTF8.GetBytes(text), ".qua");
        Check(!Read(Steady).ScrollProfile.HasSv, "unused, overridden and post-release events");
        Check(Read(Steady.Replace("StartTime: 300,", "StartTime: 800,")).ScrollProfile.HasSv,
            "independent group with active scroll");
        Check(Read(Steady.Replace("true", "false")).ScrollProfile.HasSv, "legacy BPM resets");
        Check(!Read(Steady.Replace("InitialScrollVelocity: 1", "InitialScrollVelocity: 1.005")).ScrollProfile.HasSv,
            "small timing corrections are not significant");
        var chart = Read(Zoom);
        var mods = ManiaModSet.Empty;
        var plain = PreviewAnalysis.Build(new PlayChart(4, [new(1, 450, 950)]), mods, 1000, null, default);
        Check(plain.Scroll == null && plain.Preview.Lanes[1].SequenceEqual([450, 950]),
            "plain preview only needs lane timings");
        var simultaneous = new PlayChart(4, [
            new(0, 500, 1800), new(1, 500, 500), new(2, 501, 501),
            new(3, 501, 501) { Kind = NoteKind.Mine }, new(1, 1800, 1800),
            new(2, 1800, 1800) { Kind = NoteKind.Lift }
        ], new ChartTiming([new(0, 500), new(1500, 400)]));
        var density = ChartProgress.Build(simultaneous, new([ManiaModId.DoubleTime]), 3000);
        Check(density.Press.SequenceEqual([3f, 1f]) && density.ChordPress.SequenceEqual([2f, 0f]) &&
            density.Release.SequenceEqual([0f, 2f]) && density.Bpm.SequenceEqual([180f, 225f]),
            "preview groups exact multi-key heads only and applies the rate to NPS and BPM");
        var guides = new PreviewScroll(simultaneous, true);
        guides.BeginFrame(1200, 1, -100, 500);
        Check(guides.VisibleBars().SequenceEqual([300f]), "preview keeps measure guides on the scroll clock");
        var correction = Read(Steady.Replace("InitialScrollVelocity: 1", "InitialScrollVelocity: 1.00005"));
        var small = PreviewAnalysis.Build(correction, mods, 2000, null, default);
        Check(!correction.ScrollProfile.HasSv && small.Scroll != null && small.Progress!.HighSpeed[0] > 1,
            "projection retains sub-threshold corrections");
        var lead = new PlayChart(4, [new(0, 500, 500)], new ChartTiming([], [
            ScrollTrack.FromKeyframes(-1, [new(0, 1)], [])]));
        var intro = PreviewAnalysis.Build(lead, mods, 1000, null, default);
        intro.Scroll!.BeginFrame(-200, 1, -300, 800);
        Check(intro.Progress!.LowSpeed.Length == 0 && intro.Scroll.Project(0, 0, out _).Head == 300,
            "a clipped progress trace cannot disable projection of the lead-in");
        var jump = Read(Steady.Replace("StartTime: 200, Multiplier: -1", "StartTime: 199.875, Multiplier: -2000"));
        Check(jump.ScrollProfile.HasSv && ChartProgress.Build(jump, mods, 2000).LowSpeed[0] == -2000,
            "one eighth of a millisecond reversed in a one second bin");
        var profile = ChartProgress.Build(chart, mods, 4000);
        Check(chart.ScrollProfile.HasSv && profile.IncludesZoom &&
            profile.LowSpeed.SequenceEqual([0f, -1f, 3f, 1f]) && profile.HighSpeed.SequenceEqual([1f, 0f, 3f, 1f]),
            "SSF-only ramps, jumps and audio tail");
        var analysis = PreviewAnalysis.Build(chart, mods, 3000, null, default);
        var preview = analysis.Scroll!;
        preview.BeginFrame(500, 1, -100, 500);
        Check(preview.VisibleNotes(1, out _).SequenceEqual([0]) && preview.Project(1, 0, out _).Head == 250,
            "live preview follows SSF");
        preview.BeginFrame(1000, 1, -100, 500);
        Check(preview.Project(0, 0, out _).Tail == 0, "zero crossing");
        var cs = new ManiaModSet([ManiaModId.ConstantSpeed]);
        var locked = PreviewAnalysis.Build(chart, cs, 3000, null, default);
        locked.Scroll!.BeginFrame(500, 1, -100, 500);
        Check(locked.Scroll.Project(1, 0, out _).Head == 500 &&
            locked.Progress!.LowSpeed.Length == 0 && chart.ScrollProfile.HasSv,
            "CS suppresses the preview effect only");
        Check(analysis.Preview.Lanes.Length == 0 && locked.Preview.Lanes.Length == 0 &&
            analysis.Preview.Density.SequenceEqual(locked.Preview.Density), "projection needs no duplicate note arrays");
        await NsvPractice(chart, Read(Steady));
        var ramp = new PlayChart(4, [new(0, 0, 3000)], new ChartTiming([], [
            new ScrollTrack(1, [new(1000, 2)], [new(0, -1, 2000), new(1000, 2, 250)])]));
        var p = ChartProgress.Build(ramp, mods, 3000);
        Check(p.LowSpeed.SequenceEqual([0f, 0f, 4f]) && p.HighSpeed.SequenceEqual([1f, 4f, 4f]),
            "interrupted duration ramp, followed by plateau");
        await Catalog(cs);
        Console.WriteLine("SV labels, cache, filters and preview projection passed");
    }

    private static void CatalogThresholds()
    {
        static ScrollProfile Profile(params ScrollChange[] changes) =>
            new PlayChart(4, [new(0, 0, 100_000)], new ChartTiming([], [new ScrollTrack(1, changes)])).ScrollProfile;

        // Sixteen 25 ms alternations in a single accent, as in BAD ACCESS.
        var accent = Profile([.. Enumerable.Range(0, 16).Select(i =>
            new ScrollChange(77_220 + 25 * i, i % 2 == 0 ? .02 : 1.98)), new(77_620, 1)]);
        Check(!accent.HasSv && accent.SuppressedBy(new([ManiaModId.ConstantSpeed])),
            "a short accent stays out of the catalog without changing CS eligibility");
        Check(!Profile(new(0, 1.5), new(5000, 1.5), new(9000, 1.5)).HasSv,
            "a fixed multiplier is not a speed pattern");
        Check(!Profile(new(0, 1.5), new(5000, 2), new(5025, 1.5), new(20000, 2),
            new(20025, 1.5), new(30000, 2), new(30025, 1.5)).HasSv,
            "short accents on a non-unit baseline cannot borrow the whole song as coverage");
        Check(!Profile(new(5000, .5), new(10000, .5), new(15000, .5), new(22000, 1),
            new(50000, 2), new(50010, 1), new(70000, 2), new(70010, 1)).HasSv,
            "one sustained tempo shift with duplicate controls and tiny accents");
        Check(Profile(new(0, 1.5), new(5000, 2), new(8000, 1.5), new(20000, 2),
            new(23000, 1.5), new(30000, 2), new(33000, 1.5)).HasSv,
            "sustained changes away from a non-unit baseline");
        var fixedZoom = new ChartTiming([], [new ScrollTrack(1, [], [new(0, 1.5)])]);
        Check(!new PlayChart(4, [new(0, 0, 100_000)], fixedZoom).ScrollProfile.HasSv,
            "fixed field scale");
        static ScrollProfile Tempo(int count, int spacing, double period) =>
            new PlayChart(4, [new(0, 0, 100_000)], new ChartTiming(Enumerable.Range(0, count + 1)
                .Select(i => new TimingChange(i * spacing, i % 2 == 0 ? 500 : period)))).ScrollProfile;
        Check(!Tempo(10, 8000, 250).HasSv && !Tempo(80, 1000, 420).HasSv,
            "ordinary BPM sections or frequent minor beat corrections");
        Check(Tempo(80, 1000, 250).HasSv, "dense high-contrast BPM tricks still change reading");
        Check(!Profile(new(5000, .95), new(20000, 1.05), new(30000, .95), new(40000, 1.05)).HasSv,
            "minor tempo corrections");
        Check(!Profile(new(10000, .5), new(11000, .5), new(12000, .5), new(30000, 1)).HasSv,
            "duplicate controls cannot turn one tempo change into a pattern");
        Check(!Profile(new(5000, .9), new(10000, 1), new(20000, 1.1), new(25000, 1)).HasSv,
            "two isolated tempo shifts do not qualify even with enough coverage");
        Check(!Profile(new(5000, .9), new(7500, 1), new(20000, 1.1), new(22500, 1),
            new(30000, .9), new(31999, 1)).HasSv, "just below seven percent coverage");
        Check(Profile(new(5000, .9), new(7500, 1), new(20000, 1.1), new(22500, 1),
            new(30000, .9), new(32000, 1)).HasSv,
            "repeated changes at the contrast and coverage thresholds");
        Check(Profile(new(5000, 0), new(5300, 1)).HasSv, "a distinct stop remains searchable");
    }

    private static async Task NsvPractice(PlayChart chart, PlayChart steady)
    {
        var selection = new ModSelection();
        selection.SetPlaybackRate(1.25);
        selection.SelectSvChart(7);
        string preferences = selection.Save();
        selection.ToggleNsv();
        Check(selection.Nsv && selection.Save() == preferences && !selection.SelectSvChart(7) &&
            !selection.ForChart(8).Contains(ManiaModId.ConstantSpeed), "NSV stays local to the selected difficulty");
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var track = new AudioEngineStartRequest("silent", 0, "", 48000, 0);
        var mods = selection.ForChart(7);
        var play = new PlaySession(chart, audio, track, mods);
        await play.StartAsync(false, default);
        foreach (var input in ManiaBeatmapModTransformer.AutoInputs(chart, mods))
            play.Tick(clock.At(input.TimeMs), 1000, input.Lane, input.Down);
        play.Tick(clock.At(chart.EndMs + 3100), 1000);
        Check(play.Finished && play.IsNsv && !play.CanRecord && play.CanReview && play.Recording != null &&
            play.Judge.Result.Perfect == play.Judge.Total && clock.PlaybackRate == 1.25,
            "cleared NSV attempt keeps timing, score display and review, never records");
        await play.StopAsync();
        Check(selection.SelectSvChart(8) && !selection.Nsv && new PlaySession(chart, audio, track, selection.Current).CanRecord,
            "switching difficulty restores normal scoring");
        selection.Toggle("constant-speed");
        Check(!new PlaySession(chart, audio, track, selection.Current).CanRecord &&
            new PlaySession(steady, audio, track, selection.Current).CanRecord &&
            !new PlaySession(steady, audio, track, selection.Current, plan: new() { MarkedSv = true }).CanRecord,
            "CS on SV, ordinary, and manually tagged difficulties");
        selection.ToggleNsv();
        Check(!selection.Nsv && !selection.Active.Contains(ManiaModId.ConstantSpeed), "footer disables saved CS");
        selection.ToggleNsv();
        selection.Toggle("constant-speed");
        Check(!selection.Nsv, "Mod panel disables temporary NSV");
        selection.ToggleNsv();
        selection.Clear();
        Check(selection.Current.IsEmpty && !selection.Nsv, "clear includes NSV");
    }

    private static async Task Catalog(ManiaModSet cs)
    {
        var folder = Directory.CreateTempSubdirectory("neko-sv-");
        try
        {
            string root = folder.FullName;
            File.WriteAllText(Path.Combine(root, "a.qua"), Zoom);
            File.WriteAllText(Path.Combine(root, "b.qua"), Steady);
            File.WriteAllText(Path.Combine(root, "sample.ogg"), "OggS");
            var index = new SongIndex(await ChartScanner.ScanAsync(root));
            var history = new SongHistory(root);
            var ratings = new SongStars(index, new(root), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            var query = new RatedSongQuery(index, ratings);
            int[] Search(string text) => query.Run(text, 0, 0, 0, history, -1, 0, default)
                .Groups.SelectMany(g => g.Charts).ToArray();
            int a = Search("format=Quaver 4K sv=yes").Single(), b = Search("sv:0").Single();
            Check(a != b && index.Charts[a].Metadata.Difficulty == "Zoom" &&
                Search("sv!=false sr>=0").SequenceEqual([a]), "combined search");
            var cached = new SongStars(index, new(root), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            cached.Resolve(a, default, new PlayChart(4, [new(0, 1, 1)]));
            Check(cached.HasSv(a, history) == true, "automatic label survives cache reload");
            int delivered = 0;
            await cached.ResolveVisibleAsync([a], () => delivered++, default, replacing: true);
            await cached.ResolveVisibleAsync([a], () => delivered++, default);
            Check(delivered == 1, "a completed but superseded badge refresh is delivered once");
            await cached.ResolveVisibleAsync([a, b], () => delivered++, default);
            Check(delivered == 2 && !cached.Pending(b), "cached selection and one new neighbour need one refresh");
            var browsing = new SongStars(index, new(root), StarAlgorithm.Osu, ManiaModSet.Empty, false);
            await browsing.ResolveVisibleAsync([a], () => delivered++, default, replacing: true);
            Check(delivered == 3 && browsing.HasSv(a, history) == true, "disk hit while skipping songs");
            var constant = ratings.WithOptions(StarAlgorithm.Osu, cs, false);
            using (var skipped = new CancellationTokenSource(160))
            {
                try { await constant.ResolveVisibleAsync([b], () => delivered++, skipped.Token, replacing: true); }
                catch (OperationCanceledException) when (skipped.IsCancellationRequested) { }
                Check(skipped.IsCancellationRequested && delivered == 3 && constant.Pending(b),
                    "superseded selection must not start a fresh rating");
            }
            var filtered = new RatedSongQuery(index, constant).Run("sv=yes", 0, 0, 0, history, -1, 0, default);
            Check(filtered.Groups.Single().Charts.SequenceEqual([a]) && constant.Pending(a) && constant.Pending(b),
                "SV remains searchable before the new Mod ratings arrive");
            constant.Resolve(a, default);
            Check(constant.HasSv(a, history) == true, "CS leaves automatic label intact");
            history.SetSvOverride(index.Charts[a], false);
            history.SetSvOverride(index.Charts[b], true);
            await history.FlushAsync();
            history = new(root);
            Check(Search("sv=true").SequenceEqual([b]) && Search("sv=no").SequenceEqual([a]),
                "opposite overrides survive reload");
            history.SetSvOverride(index.Charts[a], null);
            history.SetSvOverride(index.Charts[b], null);
            await history.FlushAsync();
            history = new(root);
            Check(Search("sv=1").SequenceEqual([a]) && history.SvOverride(index.Charts[b]) == null,
                "restore automatic detection");
        }
        finally { folder.Delete(true); }
    }
}
