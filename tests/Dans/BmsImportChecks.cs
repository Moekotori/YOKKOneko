using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using static Checks;

internal static class BmsImportChecks
{
    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("yokko-bms-import-");
        try
        {
            var library = Path.Combine(temp.FullName, "library");
            var folder = Directory.CreateDirectory(Path.Combine(temp.FullName, "library", "nested")).FullName;
            var other = Directory.CreateDirectory(Path.Combine(temp.FullName, "other")).FullName;
            var profile = Directory.CreateDirectory(Path.Combine(temp.FullName, "profile")).FullName;
            const string chart = "#TITLE Waves [EX]\n#ARTIST Test\n#BPM 160\n#WAV01 one.wav\n#WAV02 two.wav\n#00019:0102\n";
            var song = new BmsCourseSong("Waves", Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(chart))));
            var course = new BmsCourse("BMS · Manual", "A", [song, song]);
            var state = LibrarySources.Read(profile);
            async Task<BmsGradeCatalog> Import(params string[] paths)
            {
                var result = await MountedSongs.OpenDropAsync(profile, state, paths, true, new(), default, courseImport: true);
                using var mounted = result.Library ?? throw new Exception("BMS source rejected");
                mounted.Sources.Save(profile);
                state = LibrarySources.Read(profile);
                var index = mounted.Read(null).Songs;
                return new DanDirectory(index.Charts, JudgeStyle.OsuStable, local: [course]).Bms;
            }

            string file = Path.Combine(folder, "difficulty.bme");
            File.WriteAllText(file, chart.Replace("160", "161"));
            File.WriteAllBytes(Path.Combine(folder, "one.wav"), [1]);
            var initial = await Import(library);
            var target = initial.Missing("", -1, course.Series).Single();
            Check(!target.MissingSamples.Any(m => m) && target.Installed == 0, "do not identify by title");
            var before = new BmsImportSnapshot(initial, target.Id);
            File.WriteAllText(file, chart);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-5));
            var silent = await Import(library);
            Check(silent.Find(target.Id)!.MissingSamples.All(m => m) && !silent.Playable.Any() &&
                before.Compare(silent, "", -1, "").Silent == 1, "partial samples must not unlock a course");
            var invalid = await MountedSongs.OpenDropAsync(profile, state, [other], true, new(), default, courseImport: true);
            Check(invalid.Library == null && state.Roots.Length == 1, "empty folder preserves sources");
            File.WriteAllText(Path.Combine(other, "base.bms"), chart.Replace("[EX]", "[Normal]"));
            File.WriteAllBytes(Path.Combine(other, "one.ogg"), [1]);
            File.WriteAllBytes(Path.Combine(other, "two.ogg"), [2]);
            var full = await Import(other, library, library);
            Check(full.Playable.Length == 1 && state.Roots.Length == 2 &&
                before.Compare(full, "", 4, "").Outside && before.Compare(full, "", -1, "").Completed == 1,
                "match across sources and retain a single copy of each root");
            using (var reopened = await MountedSongs.OpenAsync(profile, state, ""))
            {
                var charts = reopened.Read(null).Songs.Charts;
                using var play = PlayFiles.Open(charts.Single(c => c.File.Path == file), default, storyboard: false);
                Check(play.SamplePaths.Length == 2 && play.SamplePaths.All(p => Path.GetDirectoryName(p) == other),
                    "restored sabun uses one complete bank");
            }
            var duplicate = new BmsImportSnapshot(full, 0);
            Check(duplicate.Compare(await Import(other), "", -1, "").Improved == 0, "repeat import is idempotent");
            var copy = Directory.CreateDirectory(Path.Combine(temp.FullName, "copy")).FullName;
            foreach (string path in Directory.GetFiles(other)) File.Copy(path, Path.Combine(copy, Path.GetFileName(path)));
            var ambiguous = await Import(copy);
            Check(ambiguous.Find(target.Id)!.Installed == 0, "do not guess between two sample banks");
            File.WriteAllBytes(Path.Combine(folder, "two.wav"), [2]);
            Check((await Import(library)).Playable.Length == 1, "local samples always take priority");
        }
        finally { temp.Delete(true); }
    }
}
