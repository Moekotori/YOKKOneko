using System.Text.Json;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Replays;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class LazerParityChecks
{
    private sealed record Comparison(string Id, string Title, string Difficulty, int Keys, double Od, string Mods,
        string Rules, int Holds, LazerScoreReference Original, double Accuracy, double NativeAccuracy,
        double OriginalNativeAccuracy, int MaxCombo, int Combo, int[] Counts, LazerTimingBounds? Timing)
    {
        public bool SameAccuracy => Math.Abs(Accuracy - Original.Accuracy) <= 1e-12;
        public bool SameCombo => MaxCombo == Original.MaxCombo;
        public bool? SameEndCombo => Original.Legacy ? null : Combo == Original.Combo;
        public bool SameCounts => Counts.SequenceEqual(Original.Counts);
        public bool Same => SameAccuracy && SameCombo && SameCounts;
        public bool RoundingCompatible => !SameCounts && SameCombo && SameEndCombo == true &&
            Timing?.Contains(Counts, Original.Counts) == true;
    }

    public static async Task Run(string path, string? report)
    {
        var scores = LazerScoreReference.Read(path);
        var charts = (await ChartScanner.ScanAsync(path)).Charts.Where(PlayFiles.Supported).ToArray();
        var folder = Directory.CreateTempSubdirectory("neko-parity-");
        var rows = new List<Comparison>();
        try
        {
            var imported = await new ReplayLibrary(folder.FullName).RefreshAsync(charts, [], [path],
                false, false, null, default);
            var shelf = imported.Shelf;
            Console.WriteLine($"Recorded scores {scores.Count}, matched {shelf.Ready}, skipped {imported.Skipped}");
            var clock = new Clock();
            await using var audio = new AudioSession(clock);
            for (int first = 0; first < shelf.Ready; first += 50)
            foreach (var entry in shelf.Page(ReplayFilter.Ready, -1, "", first, 50).Rows)
            {
                string id = Path.GetFileNameWithoutExtension(entry.File);
                var original = scores[id];
                var (index, replay) = ReplayFiles.Open(entry.File, charts, entry.Chart, default);
                var notes = PlayFiles.ReadNotes(charts[index], default);
                var play = new PlaySession(notes, audio, new("parity", 0, "", 48000, 0), replay: replay);
                await play.StartAsync(false, default);
                play.Tick(clock.At(notes.EndMs + 5000), 1000);
                var result = play.Judge.Result;
                if (!play.Finished || result.Count != play.Judge.Total || play.CanRecord)
                    throw new Exception($"Replay did not finish: {id}");
                if (new ReplayStudy(play.Chart, replay).Evaluate(play.Profile, 0).Result != result)
                    throw new Exception($"Replay study and playback disagree: {id}");
                if (replay.RecordedResult is not { } header || header.MaxCombo != original.MaxCombo ||
                    !Enum.GetValues<Grade>().Select(header.Hits).SequenceEqual(original.Counts) ||
                    Math.Abs(header.LazerAccuracy - original.Accuracy) > 1e-12)
                    throw new Exception($"Source statistics disagree between Realm and .osr: {id}");
                var timing = original.Legacy ? null : LazerTimingBounds.Measure(play.Chart, replay, result);
                rows.Add(new(id, entry.Title, entry.Difficulty, notes.Keys, notes.OverallDifficulty,
                    entry.Header.Mods, entry.Header.Rules, HoldsIn(notes), original, result.LazerAccuracy,
                    result.Accuracy, header.Accuracy, result.MaxCombo, result.Combo,
                    Enum.GetValues<Grade>().Select(result.Hits).ToArray(), timing));
                await play.StopAsync();
            }
        }
        finally { folder.Delete(true); }

        if (report != null) File.WriteAllText(report, JsonSerializer.Serialize(rows));
        Console.WriteLine($"Accuracy {rows.Count(r => r.SameAccuracy)}, max combo {rows.Count(r => r.SameCombo)}, " +
            $"all grades {rows.Count(r => r.SameCounts)}, exact {rows.Count(r => r.Same)}/{scores.Count}");
        Console.WriteLine($"Within release rounding (still mismatches) {rows.Count(r => r.RoundingCompatible)}, " +
            $"end combo {rows.Count(r => r.SameEndCombo == true)}/{rows.Count(r => !r.Original.Legacy)}");
        foreach (var r in rows.Where(r => !r.Same).OrderBy(r => r.RoundingCompatible).Take(12))
            Console.WriteLine($"{r.Id[..8]} {r.Rules} {r.Mods} {r.Keys}K OD{r.Od} LN{r.Holds} " +
                $"{r.Original.Accuracy:P6} -> {r.Accuracy:P6}, {r.Original.MaxCombo} -> {r.MaxCombo} " +
                $"delta [{string.Join(',', r.Counts.Zip(r.Original.Counts, (a,b) => a-b))}]");
        if (scores.Count == 0 || rows.Count != scores.Count || rows.Any(r => !r.Same || r.SameEndCombo == false))
            Environment.ExitCode = 1;
    }

    private static int HoldsIn(PlayChart chart)
    {
        int count = 0;
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (var note in chart.Lane(lane))
                if (note.IsHold) count++;
        return count;
    }
}
