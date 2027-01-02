namespace YokkoNeko.Library.Dans;

// Keep only the previous level of readiness. Chart indices change when sources are merged.
public sealed class BmsImportSnapshot
{
    private readonly Dictionary<BmsCourseKey, (int Installed, int Silent)> before = [];
    private readonly BmsCourseKey? target;
    private readonly record struct BmsCourseKey(string Series, string Rank, string Charts)
    {
        public BmsCourseKey(BmsGrade grade) : this(grade.Course.Series, grade.Course.Rank,
            string.Join("/", grade.Course.Songs.Select(s => s.Hash))) { }
    }

    public BmsImportSnapshot(BmsGradeCatalog catalog, int inspecting)
    {
        foreach (var grade in catalog.Grades)
        {
            var key = new BmsCourseKey(grade);
            before[key] = (grade.Installed, grade.MissingSamples.Count(m => m));
            if (grade.Id == inspecting) target = key;
        }
    }

    public (int Focus, int Improved, int Completed, int Silent, bool Outside) Compare(
        BmsGradeCatalog catalog, string query, int keys, string series)
    {
        string[] words = query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        int best = 0, focus = 0, improved = 0, completed = 0, silent = 0;
        bool outside = false;
        foreach (var grade in catalog.Grades)
        {
            var key = new BmsCourseKey(grade);
            var previous = before.GetValueOrDefault(key);
            int missing = grade.MissingSamples.Count(m => m);
            bool gained = grade.Installed > previous.Installed;
            if (gained) improved++;
            if (gained && grade.Complete) completed++;
            if (missing > previous.Silent) silent++;
            if (!gained && missing <= previous.Silent && key != target) continue;
            bool visible = (keys is 0 or BmsGradeCatalog.Filter || grade.Keys == keys) &&
                (series == "" || series == grade.Course.Series) && grade.Matches(words);
            int score = (visible ? 4 : 0) + (grade.Complete ? 3 : gained ? 2 : 1);
            if (key == target) score = 8;
            if (score <= best) continue;
            (best, focus, outside) = (score, grade.Id, !visible);
        }
        return (focus, improved, completed, silent, outside);
    }
}
