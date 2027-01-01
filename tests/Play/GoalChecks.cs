using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class GoalChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Goals: " + message);
    }

    public static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("neko-goals-");
        try
        {
            var chart = new IndexedChart(ChartSource.Local, new("chart.mc"), "a123",
                new(ChartFormat.Malody, "Title", "Artist", "", "7K", 7, 10, 0, 170, 8000, null, null),
                new("song.wav"), null, null, 0, 0);
            var history = new SongHistory(folder.FullName);
            var goals = new TrainingGoals(history);
            double rate = 180d / 170;
            var draft = TrainingGoals.Draft(chart, false, rate);
            Check(goals.Store(draft, rate, .97, 3) && goals.Store(draft, rate, .99, 1) &&
                !goals.Store(draft, rate, .99, 2) && !goals.Store(draft, 0, .97, 3), "distinct thresholds and validation");
            LocalScore Score(double a, long t) => new(draft.Chart, 999000, a, 200, t, "") { Keys = 7, FixedRate = rate };
            history.Record(Score(1, 10) with { FixedRate = 1.06 });
            history.Record(Score(1, 11) with { Keys = 4 });
            history.Record(Score(1, 12) with { FixedRate = null });
            history.Record(Score(1, 13) with { Chart = "else" });
            Check(goals.NextTarget(draft.Chart, 7, rate) == .99 && goals.NextTarget(draft.Chart, 4, rate) == null &&
                goals.NextTarget(draft.Chart, 7, 1.06) == null, "live priority and exact key/rate");
            Check(goals.Read().All(x => x.Best == null), "exact rate, layout, unknown and unrelated scores");
            var pass = Score(.97, 200);
            Check(goals.Reached(pass) == .97, "first threshold");
            history.Record(pass);
            Check(goals.Reached(pass) == 0 && goals.Reached(Score(1, 201)) == .99, "no repeat celebration");
            history.Record(Score(.98, 350));
            history.Record(Score(.971, 150));
            history.Toggle("keep");
            await history.FlushAsync();
            var restored = new SongHistory(folder.FullName);
            goals = new(restored);
            var rows = goals.Read();
            Check(rows is [{ Best: .98, Achieved: null }, { Best: .98, Achieved: 150 }] &&
                rows[0].Goal.Rate == rate && restored.Favourites.Contains("keep"), "restore, earliest clear and PB");
            var goal = rows[0].Goal;
            Check(goals.NextTarget(draft.Chart, 7, rate) == .99, "next unmet goal");
            Check(TrainingGoals.Locate([chart], false, goal, default) == 0 &&
                TrainingGoals.Locate([], false, goal, default) == -1, "matching and missing source");
            Check(goals.Store(goal, rate, .98, 2) && goals.Read().Any(x => x.Achieved == 350) &&
                !goals.Store(goal, rate, .92, 3) && goals.Remove(goal.Id) && !goals.Remove(goal.Id), "edit and remove");
            Check(goals.NextTarget(draft.Chart, 7, rate) == .97, "retain achieved goal when none pending");
            await restored.FlushAsync();
            Check(new TrainingGoals(new SongHistory(folder.FullName)).Read().Length == 1, "persistent delete");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("Goal storage, exact rates, history and first clear passed");
    }
}
