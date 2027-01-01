using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

static class PracticePatternChecks
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception("Pattern Mod " + why);
    }

    private static Note[] Ordered(PlayChart chart) => Enumerable.Range(0, chart.Keys)
        .SelectMany(i => chart.Lane(i).ToArray()).OrderBy(note => note.StartMs).ToArray();

    public static async Task Run()
    {
        var selection = new ModSelection();
        selection.Toggle("invert");
        await using var audio = new AudioSession(new Clock());
        foreach (int keys in new[] { 4, 7 })
        {
            var source = Enumerable.Range(0, 24).Select(i => new Note(i % keys, 250 * i, 250 * i)).ToArray();
            var chart = new PlayChart(keys, source, new([new(0, 500), new(3500, 333)]));
            foreach (var drill in OsuManiaModParityCatalog.Drills)
            {
                selection.Toggle(drill.Key);
                var mods = selection.Active;
                Check(mods.Drill == drill.Id && mods.Mods.Count == 1, "exclusive " + drill.Key);
                var restored = new ModSelection();
                Check(restored.Load(selection.Save()) && restored.Active.IsEmpty, "session only");
                var converted = ManiaBeatmapModTransformer.Apply(chart, mods);
                var rows = Ordered(converted);
                Check(Ordered(chart).SequenceEqual(source) && converted.Timing == chart.Timing &&
                    rows.SequenceEqual(Ordered(ManiaBeatmapModTransformer.Apply(chart, mods))) &&
                    rows.Select(n => n.StartMs).Distinct().SequenceEqual(source.Select(n => n.StartMs)),
                    "source, timing and determinism");
                Check(drill.Id switch
                {
                    ManiaModId.DrillJack => rows[..6].All(n => n.Lane == 0) && rows[6].Lane == 1,
                    ManiaModId.DrillChord => rows.Length == 48 && rows.Count(n => n.Sample.Muted) == 24,
                    ManiaModId.DrillSwitch => rows[0].Lane == 0 && rows[1].Lane == keys - 1 && rows[4].Lane == 1,
                    _ => converted.HasLongNotes && rows[0].EndMs == 500 && rows[^1].EndMs == chart.EndMs
                }, "shape " + drill.Key);
                var session = new PlaySession(chart, audio, new("silent", 0, "", 48000, 0), mods, preparedChart: converted);
                Check(!session.CanRecord && session.CanReview && session.Recording != null &&
                    ReferenceEquals(converted, session.Chart), "reviewable, not ranked, cached");
                var judge = new Judgement(converted, mods);
                foreach (var input in ManiaBeatmapModTransformer.AutoInputs(converted, mods)) judge.Apply(input);
                judge.Advance(chart.EndMs + 2000);
                Check(judge.Result.Perfect == judge.Total, "playable " + drill.Key);
            }
        }
        selection.Toggle("hold-off");
        Check(selection.Active.Drill == null, "hold removal excludes practice");
        bool rejected = false;
        try
        {
            ManiaBeatmapModTransformer.Apply(new(4, [new Note(0, 10, 10) { Kind = NoteKind.Mine }]),
                new([ManiaModId.DrillJack]));
        }
        catch (InvalidDataException e) { rejected = e.Message == "issue.mods.drill_chart"; }
        Check(rejected, "never reinterpret mines as ordinary notes");
        try
        {
            ManiaBeatmapModTransformer.Apply(new(4, [new(0, 1000, 1000)]), new([ManiaModId.DrillHold]));
            throw new Exception("Expected a clear error instead of an LN drill with no holds");
        }
        catch (InvalidDataException e) when (e.Message == "issue.mods.drill_spacing") { }
    }
}
