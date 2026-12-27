using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Windows.Difficulty;

internal static class SkillRatingChecks
{
    private static void Check(bool condition, string what)
    {
        if (!condition) throw new Exception("Rating: " + what);
    }

    public static async Task Run(SongIndex index, int four, int seven, string root, bool native)
    {
        var history = new SongHistory(Path.Combine(root, "rating"));
        string chart = SongHistory.Identity(index.Charts[four]);
        var mods = ManiaModSet.Empty;
        var first = new LocalScore(chart, 1, .93, 1, 1, "")
        {
            Keys = 4, Title = "First", Configuration = ManiaModConfigurationCodec.Capture(mods),
            Fingerprint = mods.Fingerprint, Ssr515 = [20, 1, 2, 3, 4, 5, 6, 7]
        };
        var improved = first with { Accuracy = .98, Played = 2, Title = "Second", FixedRate = 1.2,
            Ssr515 = [21, 7, 6, 5, 4, 3, 2, 1], StarSystem = StarAlgorithm.Osu };
        history.Record(first);
        history.Record(improved);
        history.Record(improved with { FixedRate = 1.2, Accuracy = .91, Ssr515 = null, Configuration = null });
        history.Record(first with { Keys = 7, Chart = SongHistory.Identity(index.Charts[seven]), Accuracy = .88,
            ThumbRevision = LocalScore.SharedThumbRevision });
        await history.FlushAsync();
        var saved = new SongHistory(Path.Combine(root, "rating"));
        var model = new RatingCalculator((_, _, _) => null, (values, _) => values);
        var profile = PlayerRating.Read(saved.All, 4, model, default);
        Check(profile is { Charts: 1, Plays: 2, Skills.Length: 7 } &&
            profile.Skills.Select(s => s.Rating).SequenceEqual([7f, 6, 5, 4, 5, 6, 7]) &&
            profile.Skills[0].Title == "Second" && profile.Skills[6].Title == "First" &&
            Math.Abs(profile.Overall - 40d / 7) < .0001, "one PB per axis across algorithms and rates");
        Check(PlayerRating.Read(saved.All, 7, model, default)?.Skills[1].Name == "Chordstream", "7K split");
        var terms = SkillRanges.Read("msd.jackspeed>=5.4 jack<=7 rate=1.2x pb>=92% js<=14");
        Check(terms[10] == 5.4 && terms[11] == 7 && terms[16] == 1.2 && terms[18] == 92 && terms[5] == 14,
            "aliases, inclusive and exact limits");
        terms[18] = 98;
        const string original = "title=\"A Song\" pattern=Jack jack>5.4 jack<=7 rate=1.2x pb>=92% js<=14";
        var next = SkillRanges.Edit(original, terms);
        Check(next.Contains("jack>5.4") && next.Contains("acc>=98") && !next.Contains("pb>") &&
            SkillRanges.Edit(next, [], true) == "\"title=A Song\" pattern=Jack", "change numeric filter only");
        terms[10] = 15;
        Check(SkillRanges.InvalidRange(terms) == 5, "reversed range");
        int calls = 0;
        float[] Measure(PatternRows rows, CancellationToken token)
        {
            calls++;
            return [20 * rows.Rate, 5, 3, 1, 4, 15 * rows.Rate, 8, 2];
        }
        var stars = new SongStars(index, new StarCache(root), StarAlgorithm.Sunny, mods, false, Measure);
        SongPage Query(string expression, int keys = 4) =>
            new RatedSongQuery(index, stars).Run(expression, keys, 0, 0, saved, -1, 0, default);
        var page = Query("format=Etterna rate>=0.9 rate<=1.3 jack>=18 msd<=24 cj<9 acc>=95 pattern=Jack");
        Check(page.Groups.Single().Charts.Single() == four && page.MatchedRates?[four] == 1.2 &&
            calls == 1 && stars.Pending(four), "one agreed rate, cheap PB first, stars untouched");
        Check(Query("rate>=0.9 rate<=1.3 jack>=18 acc<=95").Groups.Length == 0,
            "no combining 1x accuracy with 1.2x MSD, including lower attempts");
        Check(Query("acc=93 rate=1 jack=15").Groups.Length == 1 && Query("acc=98").Groups.Length == 0,
            "old configuration recovery and default current rate");
        Check(Query("rate=1.175 jack>=17.6").MatchedRates?[four] == 1.175, "non-grid rate");
        Check(Query("rate=1.00005").MatchedRates?[four] == 1.00005, "exact bounds near active rate");
        int before = calls;
        Check(Query("rate=1.175 jack>=17.6").Groups.Length == 1 && before == calls, "bounded cache hit");
        Check(Query("rate=1.5 acc<=100").Groups.Length == 0 && Query("rate>3").Groups.Length == 0,
            "unknown PB never becomes zero, bounds respected");
        Check(Query("chordstream=3 bracketing=1 rate=1.05", 7).Groups.Single().Charts.Single() == seven, "7K aliases");
        Check(Query("rate>=1.1 rate<=1.25 msd=24").MatchedRates?[four] == 1.2, "rate scan with no PB requirement");
        if (native)
        {
            var real = new RatingCalculator(MinaCalc.TryScore, MinaCalc.TryAggregate);
            foreach (int id in new[] { four, seven })
            {
                var play = PlayFiles.ReadNotes(index.Charts[id], default);
                var a = PatternHistory.Evaluate(play, mods, .96, MinaCalc.TryRate, real, default);
                var b = PatternHistory.Evaluate(play, mods, .80, null, real, default, a.Pattern);
                Check(a.Ssr is { Length: 8 } && b.Ssr?[0] < a.Ssr[0] && a.Pattern.Msd?[0] != a.Ssr[0],
                    "native SSR uses score, not MSD");
                var score = first with { Ssr515 = a.Ssr, Keys = play.Keys,
                    ThumbRevision = play.Keys == 7 ? LocalScore.SharedThumbRevision : 0 };
                var aggregate = PlayerRating.Read([score], play.Keys, real, default);
                Check(aggregate is { Overall: > 0 } && PlayerRating.Read([score, score], play.Keys, real, default)?.Overall ==
                    aggregate.Overall, "native player aggregation deduplicates plays");
                Check(PatternHistory.Evaluate(play, new([ManiaModId.Autoplay]), 1, null, real, default).Ssr == null,
                    "automated scores excluded");
            }
            var legacy = first with { Ssr515 = null, Pattern = PatternSkill.Stream };
            Check(PatternHistory.Resolve([legacy], index.Charts, StarAlgorithm.Osu, MinaCalc.TryRate, default, real)
                .Single().Ssr515 is { Length: 8 } && legacy.Ssr515 == null, "legacy SSR without rewriting scores");
        }
        Console.WriteLine("Seven-axis SSR, player rating, accuracy and rate ranges passed");
    }
}
