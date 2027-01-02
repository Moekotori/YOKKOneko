using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Dans;

public readonly record struct DanImportResult(int Grade, int Chart, int Improved, int Completed,
    int Silent, bool Outside);

// Compare stable track identities, not row numbers or display names. The same
// rank can have different editions; a split course can also gain another stage.
public sealed class DanImportSnapshot
{
    private readonly BmsImportSnapshot bms;
    private readonly HashSet<string> known = new(StringComparer.Ordinal);

    public DanImportSnapshot(DanDirectory directory, int inspecting)
    {
        bms = new(directory.Bms, inspecting);
        foreach (var course in directory.Entries)
            if (course.BmsId == 0) known.Add(Identity(directory, course));
    }

    private static string Identity(DanDirectory directory, DanEntry course) =>
        string.Join("/", course.Tracks.Select(t => SongHistory.Identity(directory.Charts[t.Index])));

    public DanImportResult Compare(DanDirectory directory, string query, int keys, string series)
    {
        var grades = bms.Compare(directory.Bms, query, keys, series);
        var fresh = new List<int>();
        for (int i = 0; i < directory.Entries.Length; i++)
        {
            var course = directory.Entries[i];
            if (course.BmsId == 0 && !known.Contains(Identity(directory, course))) fresh.Add(i);
        }

        int grade = grades.Focus, chart = -1;
        bool outside = grades.Outside;
        if (fresh.Count > 0)
        {
            var visible = directory.Search(query, keys, series).ToHashSet();
            int first = fresh.FindIndex(visible.Contains);
            if (grades.Improved + grades.Silent == 0 || first >= 0 && outside)
            {
                grade = 0;
                outside = first < 0;
                chart = directory.Entries[fresh[Math.Max(0, first)]].Tracks[0].Index;
            }
        }
        return new(grade, chart, grades.Improved + fresh.Count,
            grades.Completed + fresh.Count, grades.Silent, outside);
    }
}
