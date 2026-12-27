using YokkoNeko.Core.Mods;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class SelectionChecks
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    public static async Task Run()
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
        var scan = await ChartScanner.ScanAsync(path);
        var library = new SongIndex(scan, rootName: "YOKKO Originals");
        Check(library.Packs is [{ Kind: PackKind.Folder, Four: 2, Seven: 2 }], "directory pack");
        Check(library.QueryPacks("originals", 7, PackKind.Folder) is [{ Four: 0, Seven: 2 }], "named folder search");
        await PackChecks.Run(path);
        await LibraryChecks.Run(path);
        var folder = Directory.CreateTempSubdirectory("yokko-selection-");
        try
        {
            var history = new SongHistory(folder.FullName);
            SongGroup[] Query(string text, int keys = 0, SongShelf shelf = SongShelf.All) =>
                library.Query(text, keys, shelf, SongOrder.Title, history);
            var builtins = Query("");
            Check(builtins.Length == 2 && builtins.All(g => g.Charts.Length == 2), "grouping");
            var four = Query("blue yokko 4k").Single();
            int first = four.Charts.Single();
            int seven = Query("overdrive", 7).Single().Charts.Single();
            Check(first != seven && library.GroupOf(seven).Key == four.Key, "stable difficulty IDs");
            Check(Query("overdrive", 4).Length == 0, "key filter");
            Check(Query("mania", 7).Length == 2, "format search");
            var chart = library.Charts[first];
            var identity = SongHistory.Identity(chart);
            var other = SongHistory.Identity(chart with { Metadata = chart.Metadata with { DifficultyIndex = 1 } });
            Check(identity != other, "multi-chart files");
            history.Toggle(four.Key);
            history.Played(four.Key);
            history.Record(new(identity, 954378, .954378, 64, 123, "DT"));
            history.Record(new(identity, 780000, .78, 18, 234, ""));
            await history.FlushAsync();
            Check(history.Error == null, "write history");
            history = new SongHistory(folder.FullName);
            Check(Query("", 0, SongShelf.Favourites).Single().Id == four.Id, "persisted favourite");
            Check(Query("", 0, SongShelf.Recent).Single().Id == four.Id, "persisted recent shelf");
            Check(history.For(identity) is [{ Grade: "S", Mods: "DT" }, { Grade: "C" }] &&
                history.For(other).Count == 0 && history.For(SongHistory.Identity(library.Charts[seven])).Count == 0,
                "keep every run and isolate difficulty histories");

            var log = Path.Combine(folder.FullName, "scores.jsonl");
            File.AppendAllText(log, "{\"Chart\":\"interrupted");
            var exact = new ManiaModSet([ManiaModId.DoubleTime, ManiaModId.Random],
                randomSeed: 382, fixedRateSpeedChange: 1.25);
            history = new SongHistory(folder.FullName);
            history.Record(new(identity, 980000, .98, 75, 345, string.Join(" ", exact.DisplayLabels))
            {
                Configuration = ManiaModConfigurationCodec.Capture(exact), Fingerprint = exact.Fingerprint
            });
            await history.FlushAsync();
            history = new SongHistory(folder.FullName);
            var saved = history.For(identity);
            Check(saved.Count == 3 && saved[^1].Mods.Contains("1.25") &&
                ManiaModConfigurationCodec.Restore(saved[^1].Configuration!).Fingerprint == exact.Fingerprint,
                "append after torn row keeps exact rate and seed");
            File.WriteAllText(log, File.ReadAllText(log).TrimEnd('\r', '\n'));
            history.Record(new(identity, 990000, .99, 76, 456, ""));
            await history.FlushAsync();
            Check(new SongHistory(folder.FullName).For(identity).Count == 4, "append after missing newline");
            using (File.Open(log, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                history.Record(new(identity, 980000, .98, 71, 457, ""));
                await history.FlushAsync();
                Check(history.ScoreError != null, "report a locked score file");
            }
            history.Record(new(identity, 990001, .99, 76, 458, ""));
            await history.FlushAsync();
            Check(history.ScoreError == null && new SongHistory(folder.FullName).For(identity).Count == 5,
                "fresh writes recover after file unlock");

            var notes = PlayFiles.ReadNotes(chart, default);
            var timeline = ChartPreview.Build(notes, 30_000);
            Check(timeline.Lanes.Length == 4 && timeline.Lanes.Sum(l => l.Length) == notes.Count * 2 &&
                timeline.Lanes.All(l => l.SequenceEqual(l.Order())) && timeline.Density.Max() == 100, "preview note times");

            var mods = new ModSelection();
            mods.Toggle("mirror");
            mods.SetPlaybackRate(1.25);
            Check(mods.Active.Contains(ManiaModId.DoubleTime) && mods.Active.PlaybackRate == 1.25, "faster");
            mods.SetPlaybackRate(.75);
            Check(mods.Active.Contains(ManiaModId.HalfTime) && mods.Active.PlaybackRate == .75, "slower");
            mods.SetPlaybackRate(1);
            Check(mods.Active.FixedRateMod == null && mods.Active.Contains(ManiaModId.Mirror), "preserve other Mods");

            var clock = new Clock();
            await using var audio = new AudioSession(clock);
            var transport = new PreviewSession(audio);
            var lease = new TestLease();
            var request = new AudioEngineStartRequest("preview", default, null, 48000, 0);
            var opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            transport.Start(token =>
            {
                opening.SetResult();
                token.WaitHandle.WaitOne(800);
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("superseded open was not cancelled");
            });
            await opening.Task.WaitAsync(TimeSpan.FromSeconds(1));
            transport.Start(_ => (request, lease));
            await Wait(transport);
            Check(clock.Request == request with { CaptureSpectrum = true } && !lease.Disposed, "only latest preview started");
            transport.Toggle();
            await Wait(transport);
            transport.Seek(.65);
            await Wait(transport);
            Check(transport.Paused && transport.Position == 650, "seek on paused preview");
            await transport.StopAsync();
            Check(lease.Disposed && transport.Duration == 0, "release preview before gameplay");
            Console.WriteLine("Song selection checks passed");
        }
        finally
        {
            foreach (var item in folder.GetFiles()) item.Delete();
            folder.Delete();
        }
    }

    private static async Task Wait(PreviewSession player)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        while (player.Busy) await Task.Delay(1, timeout.Token);
        Check(player.Error == null, player.Error ?? "preview command");
    }

    private sealed class TestLease : IDisposable
    {
        public bool Disposed;
        public void Dispose() => Disposed = true;
    }
}
