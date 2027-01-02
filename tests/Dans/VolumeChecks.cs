using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using static Checks;

internal static class VolumeChecks
{
    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("yokko-volumes-");
        try
        {
            string FileAt(string name) => Path.Combine(temp.FullName, name);
            foreach (string path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fixtures")))
                File.Copy(path, FileAt(Path.GetFileName(path)));
            var profile = temp.CreateSubdirectory("profile").FullName;
            foreach (string name in new[] { "osz.part2.rar", "locked.7z.004", "split.zip.002", "native.z02", "secure.zip", "plainheader.7z" })
            {
                bool rar = name.EndsWith(".rar");
                var prompts = new List<bool>();
                using var scope = new ArchivePasswordScope((file, retry, _) =>
                {
                    prompts.Add(retry);
                    return prompts.Count switch { 1 => "wrong", 2 => "test-123", _ => null };
                });
                var files = DroppedFiles.Identify([FileAt(name), FileAt(name)], default);
                Check(files.Songs.Length == 1, "one volume group " + name);
                var result = await MountedSongs.OpenDropAsync(profile, LibrarySources.Read(profile),
                    [FileAt(name), files.Songs[0]], true, new(), default, courseImport: true);
                using var mounted = result.Library ?? throw new Exception(name + " " + result.Warning + " prompts " + prompts.Count);
                var charts = mounted.Read(null).Songs.Charts;
                Check(charts.Length == (rar ? 1 : 2) && result.Accepted == 1, name + " chart count");
                foreach (var chart in charts)
                {
                    using var play = PlayFiles.Open(chart, default);
                    Check(File.Exists(play.AudioPath) || play.SamplePaths.Any(File.Exists), name + " audio");
                }
                Check(rar ? prompts.Count == 0 : prompts.SequenceEqual([false, true]), "prompt sequence " + name);
                Console.WriteLine("Opened " + name);
            }
            var bytes = File.ReadAllBytes(FileAt("mixed.rar"));
            File.WriteAllBytes(FileAt("raw.rar.001"), bytes[..1500]);
            File.WriteAllBytes(FileAt("raw.rar.002"), bytes[1500..]);
            Check((await ChartScanner.ScanAsync(FileAt("raw.rar.002"))).Charts.Count == 2, "byte-split RAR");
            File.Delete(FileAt("native.z02"));
            var tail = await ChartScanner.ScanAsync(FileAt("native.z01"));
            Check(tail.Charts.Count == 0 && tail.Issues.Any(i => i.Reason == "issue.archive.volume"), "missing z02");
            File.Delete(FileAt("locked.7z.003"));
            var broken = await ChartScanner.ScanAsync(FileAt("locked.7z.004"));
            Check(broken.Charts.Count == 0 && broken.Issues.Any(i => i.Reason == "issue.archive.volume"), "missing volume");
            File.Copy(FileAt("secure.zip"), FileAt("cancel.zip"));
            using var cancel = new ArchivePasswordScope((_, _, _) => null);
            var skipped = await ChartScanner.ScanAsync(FileAt("cancel.zip"));
            Check(skipped.Charts.Count == 0 && skipped.Issues.Any(i => i.Reason == "issue.archive.skipped"), "cancel");
        }
        finally { temp.Delete(true); }
    }
}
