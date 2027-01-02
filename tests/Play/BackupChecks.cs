using System.IO.Compression;
using YokkoNeko.Library.Backup;
using YokkoNeko.Library.Selection;

internal static class BackupChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Profile: " + label);
    }

    internal static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("yokko-backup-");
        try
        {
            string data = root.CreateSubdirectory("song-select").FullName;
            string file = Path.Combine(data, "shelves.json");
            var history = new SongHistory(data);
            history.Toggle("keep");
            history.EditPractice("song", new(100, 900, "intro"), false);
            var goal = new TrainingGoal("", "song", 4, "Song", "Normal", 1, .95, 3, 0);
            Check(new TrainingGoals(history).Store(goal, 1, .95, 3), "goal");
            await history.FlushAsync();
            string original = File.ReadAllText(file);
            SongHistory locked;
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                locked = new SongHistory(data);
            locked.Played("other");
            locked.Record(new("song", 123, .9, 1, 123, ""));
            await locked.FlushAsync();
            Check(locked.Error == "issue.shelves.readonly" && File.ReadAllText(file) == original &&
                new SongHistory(data).For("song").Count == 1, "lock leaves shelves intact and scores writable");

            var stale = new SongHistory(data);
            history.Played("other");
            await history.FlushAsync();
            stale.Toggle("stale");
            await stale.FlushAsync();
            Check(stale.Error == "issue.shelves.readonly" && new SongHistory(data).Recent.ContainsKey("other"),
                "stale instance");
            File.WriteAllText(file, "{broken");
            var recovered = new SongHistory(data);
            Check(recovered.Error == "issue.shelves.recovered" && recovered.Favourites.Contains("keep") &&
                recovered.PracticeFor("song").Single().Name == "intro" &&
                !new TrainingGoals(recovered).Store(goal, 1, .95, 3), "recover practice and goal");
            recovered.Played("again");
            await recovered.FlushAsync();
            Check(File.ReadAllText(file + ".damaged") == "{broken" && new SongHistory(data).Error == null,
                "repair retains damaged input");

            var replay = Path.Combine(root.CreateSubdirectory("song-select/replays").FullName, "sample.ynr");
            File.WriteAllText(replay, "take");
            File.WriteAllText(Path.Combine(root.FullName, "shortcuts.cfg"), "keys");
            File.WriteAllText(Path.Combine(root.FullName, "community.cfg"), "private");
            var day = new DateOnly(2026, 1, 1);
            void Backup(int delta) => PlayerBackup.Create(root.FullName, day.AddDays(delta), default);
            Backup(0);
            var backups = Path.Combine(root.FullName, "backups");
            var latest = Path.Combine(backups, "latest.zip");
            var first = File.ReadAllBytes(latest);
            recovered.Toggle("later");
            await recovered.FlushAsync();
            Backup(0);
            var before = File.ReadAllBytes(latest);
            Check(!first.SequenceEqual(before) &&
                first.SequenceEqual(File.ReadAllBytes(Path.Combine(backups, "profile-20260101.zip"))),
                "daily snapshot survives same-day changes");
            try
            {
                PlayerBackup.Create(root.FullName, day.AddDays(1), new CancellationToken(true));
                throw new Exception("Expected cancellation");
            }
            catch (OperationCanceledException) { }
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try { Backup(1); throw new Exception("Expected a locked input"); }
                catch (IOException) { }
            }
            Check(before.SequenceEqual(File.ReadAllBytes(latest)) && !File.Exists(Path.Combine(backups, "profile.zip.tmp")),
                "failed backup preserves previous archive");
            File.Delete(replay);
            for (int i = 1; i <= 3; i++) Backup(i);
            Check(Directory.GetFiles(backups, "profile-*.zip").Length == 3 &&
                !File.Exists(Path.Combine(backups, "profile-20260101.zip")) &&
                File.ReadAllText(Path.Combine(backups, "song-select/replays/sample.ynr")) == "take", "retention");
            var restore = root.CreateSubdirectory("restore").FullName;
            ZipFile.ExtractToDirectory(latest, restore);
            var restored = new SongHistory(Path.Combine(restore, "song-select"));
            Check(restored.Favourites.Contains("keep") && restored.For("song").Count == 1 &&
                File.ReadAllText(Path.Combine(restore, "shortcuts.cfg")) == "keys" &&
                !File.Exists(Path.Combine(restore, "community.cfg")), "ZIP round trip");
            File.WriteAllText(file, "{}");
            File.WriteAllText(file + ".bak", "null");
            var broken = new SongHistory(data);
            broken.Played("other");
            await broken.FlushAsync();
            Check(broken.Error == "issue.shelves.readonly" && File.ReadAllText(file) == "{}", "no valid copy");
            Console.WriteLine("Shelf locks, conflicts, recovery, backup retention and restore passed");
        }
        finally { root.Delete(true); }
    }
}
