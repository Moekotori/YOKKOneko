using System.Diagnostics;
using Realms;
using YokkoNeko.Library;

// A writable Realm and a read-only Realm in the same process can share native
// state. Use a second process to exercise a mapped commit with the writer still open.
internal static class LiveLazerChecks
{
    public static void WriteFixture()
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return;
        var root = Directory.CreateTempSubdirectory("neko-live-lazer-");
        try
        {
            string Blob(char value)
            {
                string hash = new(value, 64);
                var folder = root.CreateSubdirectory(Path.Combine("files", hash[..1], hash[..2]));
                File.WriteAllText(Path.Combine(folder.FullName, hash), "metadata test");
                return hash;
            }

            // Both sets' assets exist before the watcher starts. Only Realm changes.
            string path = Path.Combine(root.FullName, "client.realm");
            string first = Blob('a'), second = Blob('b'), audio = Blob('c'), sample = Blob('d');
            LazerFixture.CreateDatabase(path, first, audio, sample);
            using var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true });
            Console.WriteLine(path);
            if (Console.ReadLine() != "import") return;
            db.Write(() => LazerFixture.AddSet(db, second, new string('a', 32), "Live", audio, sample));
            Console.ReadLine();
        }
        finally { root.Delete(true); }
    }

    public static async Task Run()
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true
        };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(LiveLazerChecks).Assembly.Location);
        start.ArgumentList.Add("--fixture-lazer-writer");
        using var writer = Process.Start(start)!;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var path = await writer.StandardOutput.ReadLineAsync(timeout.Token);
            using var library = await LibraryMount.MountAsync(path!, cancellationToken: timeout.Token);
            if (library.Snapshot.Charts.Count != 1 || !library.Watching)
                throw new Exception(library.Snapshot.Issues.FirstOrDefault()?.Reason ?? "Cannot mount an open Realm");
            var found = new TaskCompletionSource<ScanResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            library.Refreshed += update =>
            {
                if (update.IsComplete && update.Charts.Any(c => c.Metadata.Title == "Live")) found.TrySetResult(update);
            };
            var timer = Stopwatch.StartNew();
            await writer.StandardInput.WriteLineAsync("import");
            var result = await found.Task.WaitAsync(timeout.Token);
            if (writer.HasExited || result.Charts.Count != 2 || result.Progress.Reused != 1)
                throw new Exception("Live Realm addition lost previous rows or required closing the writer");
            Console.WriteLine($"PASS: live Realm-only import in {timer.ElapsedMilliseconds} ms, original row reused");
        }
        finally
        {
            writer.StandardInput.Close();
            await writer.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
        }
        if (writer.ExitCode != 0) throw new Exception("Realm fixture process failed");
    }
}
