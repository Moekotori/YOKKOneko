using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Difficulty;

internal static class EtternaRatingChecks
{
    private const StarAlgorithm Etterna = StarAlgorithm.Etterna;
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("Etterna MSD: " + message);
    }

    private static string Rows(int keys) => string.Join(",\n", Enumerable.Range(0, 96)
        .Select(i => new string('0', i % keys) + "1" + new string('0', keys - i % keys - 1))
        .Chunk(16).Select(measure => string.Join('\n', measure)));

    public static async Task Run(bool native)
    {
        var directory = Directory.CreateTempSubdirectory("neko-msd-");
        try
        {
            string root = directory.FullName;
            File.WriteAllBytes(Path.Combine(root, "sample.ogg"), [0]);
            File.WriteAllText(Path.Combine(root, "four.sm"),
                "#TITLE:Four;#MUSIC:sample.ogg;#BPMS:0=120;#NOTES:dance-single::Hard:30:0:\n" + Rows(4) + ";");
            File.WriteAllText(Path.Combine(root, "seven.ssc"),
                "#TITLE:Seven;#MUSIC:sample.ogg;#BPMS:0=60;#NOTEDATA:;#STEPSTYPE:kb7-single;#BPMS:0=120;#METER:1;#NOTES:\n" + Rows(7) + ";");
            var index = new SongIndex(await ChartScanner.ScanAsync(root));
            int four = Array.FindIndex(index.Charts, c => c.Metadata.Keys == 4);
            int seven = Array.FindIndex(index.Charts, c => c.Metadata.Keys == 7);
            Check(four >= 0 && seven >= 0, "SM and SSC indexed");
            await RatingBatchChecks.Run(index.Charts[four], index.Charts[seven], Path.Combine(root, "batch"), native);
            await SkillRatingChecks.Run(index, four, seven, root, native);
            int calls = 0;
            float[] Rate(PatternRows rows, CancellationToken token)
            {
                calls++;
                Check(rows.Rows.Length == 96 && rows.Rows[1].Seconds == .125f, "per-chart BPM");
                return [(rows.Keys == 4 ? 18.376f : 22.25f) * rows.Rate, 12, 3, 4, 5, 6, 7, 8];
            }

            var history = new SongHistory(root);
            var cache = new StarCache(root);
            var visible = new SongStars(index, cache, StarAlgorithm.Osu, ManiaModSet.Empty, false,
                (_, _) => [20, 18.5f, 2, 3, 4, 5, 20, 7]);
            await visible.ResolveVisibleAsync([four, seven], () => { }, default, patternCount: 1);
            Check(visible.Labels(four) == (PatternSkill.Chordjack, PatternSkill.Stream) &&
                visible.Labels(seven) == default && !visible.Pending(seven), "ordered labels only on named rows");
            await visible.ResolveVisibleAsync([seven], () => { }, default, patternCount: 1);
            Check(visible.Labels(seven) == visible.Labels(four) &&
                visible.WithOptions(StarAlgorithm.Osu, new([ManiaModId.DoubleTime]), false).Labels(seven) == default,
                "already rated row gains labels, changing mods clears them");
            var ratings = new SongStars(index, cache, Etterna, ManiaModSet.Empty, false, Rate);
            var preview = ratings.AnalyzePreview(four, 0, default);
            Check(preview.Difficulty is { Algorithm: Etterna, Stars: 18.38 } && preview.Pattern.Msd?[0] == 18.376f &&
                calls == 1, "single overall + radar pass, independent of METER");
            var query = new RatedSongQuery(index, ratings);
            var sorted = query.Run("format=Etterna sr>=18", 0, 0, SongOrder.Difficulty, history, -1, 0, default);
            Check(sorted.Groups.SelectMany(g => g.Charts).SequenceEqual([four, seven]), "order by MSD");
            Check(query.Run("sr=18.38 pattern=Stream", 0, 0, 0, history, -1, 0, default)
                .Groups.Single().Charts.Single() == four && calls == 2, "combined filter");
            var restored = new SongStars(index, new StarCache(root), Etterna, ManiaModSet.Empty, false, Rate);
            Check(restored.AnalyzePreview(seven, 0, default).Pattern.Msd?[0] == 22.25f && calls == 2,
                "reuse cached radar");
            var mania = ratings.WithOptions(StarAlgorithm.Osu, ManiaModSet.Empty, false);
            Check(new RatedSongQuery(index, mania).Run("msd>=20 sr<10", 0, 0, 0, history, -1, 0, default)
                .Groups.Single().Charts.Single() == seven && mania.Get(seven)?.Difficulty.Algorithm == StarAlgorithm.Osu,
                "MSD filter independent of the selected star system");
            Check(mania.AnalyzePreview(seven, 0, default).Pattern.Msd?[0] == 22.25f && calls == 2,
                "preview reuses the MSD filter result");
            Check(query.Run("", 0, SongShelf.Packs, 0, history, -1, PackKind.Stars, default)
                .Packs.Select(p => p.Name).SequenceEqual(["18 MSD", "22 MSD"]), "group by native MSD");
            var dt = new ManiaModSet([ManiaModId.DoubleTime]);
            var speed = ratings.WithOptions(Etterna, dt, false);
            var faster = speed.AnalyzePreview(four, 0, default);
            Check(faster.Difficulty.Stars == 27.56, "rate applied once");
            int measured = calls;
            var sunny = speed.WithOptions(StarAlgorithm.Sunny, dt, false);
            Check(sunny.Labels(four) == speed.Labels(four) && sunny.Pending(four), "share labels, separate ratings");
            var filtered = new RatedSongQuery(index, sunny).Run("msd>=27", 4, 0, 0, history, -1, 0, default);
            var again = sunny.WithOptions(Etterna, dt, false);
            Check(filtered.Groups.Single().Charts.Single() == four && again.Value(four) == 27.56 &&
                again.AnalyzePreview(four, 0, default).Difficulty == faster.Difficulty && calls == measured,
                "MSD search and switching back reuse the same DT calculation");
            Check(again.WithOptions(Etterna, dt, false, null).Pending(four), "removing the calculator clears its projection");
            var unavailable = new SongStars(index, cache, Etterna, dt, false);
            Check(new RatedSongQuery(index, unavailable).Run("sr<1", 0, 0, 0, history, -1, 0, default)
                .Groups.Length == 0 && unavailable.Value(four) == null, "missing calculator stays unrated");
            var chart = PlayFiles.ReadNotes(index.Charts[four], default);
            await using var output = new AudioSession(new Clock());
            var replay = new PlayReplay(ChartFormat.Etterna, "demo", "", 4, JudgementProfile.Default, dt, [], local: true);
            var round = new PlaySession(chart, output, new("test", 0, "", 48000, 0), replay: replay,
                plan: new() { Stars = Etterna }, preparedDifficulty: preview.Difficulty, calculator: Rate);
            Check(round.Difficulty == faster.Difficulty, "replay uses recorded rate");
            if (native)
            {
                await SevenKeyThumbChecks.Run(Path.Combine(root, "shared-thumb"));
                foreach (int id in new[] { four, seven })
                {
                    var actual = PreviewAnalysis.Build(PlayFiles.ReadNotes(index.Charts[id], default),
                        ManiaModSet.Empty, 0, MinaCalc.TryRate, default, Etterna);
                    Check(actual.Pattern.Msd is { Length: 8 } scores && actual.Difficulty.Stars == Math.Round(scores[0], 2)
                        && (id != four || actual.Difficulty.Stars == 8.41), "native simfile reference");
                }
            }
            Console.WriteLine("Etterna MSD, SM/SSC, radar, sort, search, cache and replay passed");
        }
        finally { directory.Delete(true); }
    }
}
