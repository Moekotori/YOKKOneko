using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

public sealed record BmsGrade(int Id, BmsCourse Course, int[] Indices, int Keys)
{
    public bool[] MissingSamples { get; init; } = [];
    public bool BuiltIn { get; init; }
    public int Installed => Indices.Count(i => i >= 0);
    public bool Complete => Installed == Indices.Length;
    public bool NeedsManualFiles => Course.Songs.Where((song, i) => Indices[i] < 0).Any(song => song.ManualOnly);
    private readonly string searchName = Compact(Course.Series + Course.Rank +
        (Course.Series == "BMS · NEW GENERATION" ? "発狂" + Course.Rank : ""));
    private static string Compact(string text) => text.Replace(" ", "").Replace("·", "")
        .Replace('发', '発').Replace('發', '発').Replace('传', '伝').Replace('傳', '伝').Replace('门', '門')
        .Replace("genocide", "GENOSIDE", StringComparison.OrdinalIgnoreCase)
        .Replace("10段", "十段").Replace("1段", "初段").Replace("一段", "初段")
        .Replace("2段", "二段").Replace("3段", "三段").Replace("4段", "四段").Replace("5段", "五段")
        .Replace("6段", "六段").Replace("7段", "七段").Replace("8段", "八段").Replace("9段", "九段");

    public bool Matches(string[] words) => words.All(word =>
        searchName.Contains(Compact(word), StringComparison.OrdinalIgnoreCase) ||
        Course.Songs.Any(s => s.Title.Contains(word, StringComparison.OrdinalIgnoreCase) ||
            s.Artist.Contains(word, StringComparison.OrdinalIgnoreCase) ||
            s.Hash.StartsWith(word, StringComparison.OrdinalIgnoreCase) ||
            s.Sha256.StartsWith(word, StringComparison.OrdinalIgnoreCase)));
}

// Negative row IDs are local to this directory. Persist the ordered chart identity
// instead: the same finale can appear in several editions of a course.
public sealed class BmsGradeCatalog
{
    public const int Filter = -1;
    private static readonly Lazy<BmsCourse[]> BuiltIn = new(() =>
    {
        using var input = typeof(BmsGradeCatalog).Assembly.GetManifestResourceStream("YokkoNeko.BmsGrades")!;
        return JsonSerializer.Deserialize<BmsCourse[]>(input)!;
    });
    private readonly BmsGrade[] grades;
    internal IReadOnlyList<BmsGrade> Grades => grades;
    public DanEntry[] Playable { get; }

    internal BmsGradeCatalog(IndexedChart[] charts, BmsCourse[] local, CancellationToken token)
    {
        var byHash = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        void Index(string? digest, int i)
        {
            if (digest is not { Length: 32 or 64 }) return;
            if (!byHash.TryGetValue(digest, out var ids)) byHash[digest] = ids = [];
            ids.Add(i);
        }
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            if (charts[i].Metadata.Format != ChartFormat.Bms || !PlayFiles.Supported(charts[i])) continue;
            Index(charts[i].Sha256, i);
            Index(charts[i].Metadata.BmsMd5, i);
        }

        var tracks = new Dictionary<int, DanTrack?>();
        var silent = new HashSet<int>();
        int Resolve(BmsCourseSong song, int keys, out bool noSamples)
        {
            noSamples = false;
            // Prefer the exact SHA when available, including an older index without MD5.
            string digest = song.Sha256.Length == 64 ? song.Sha256 : song.Hash;
            if (!byHash.TryGetValue(digest, out var ids)) return -1;
            foreach (int id in ids)
            {
                var chart = charts[id];
                if (keys != 0 && chart.Metadata.Keys != keys) continue;
                if (!tracks.TryGetValue(id, out var track))
                    tracks[id] = track = ReadTrack(id, chart, silent, token);
                if (track != null)
                {
                    noSamples = false;
                    return id;
                }
                noSamples |= silent.Contains(id);
            }
            return -1;
        }

        List<BmsGrade> rows = [];
        List<DanEntry> playable = [];
        foreach (var course in BuiltIn.Value.Concat(local))
        {
            token.ThrowIfCancellationRequested();
            var indices = new int[course.Songs.Length];
            var missing = new bool[indices.Length];
            for (int slot = 0; slot < indices.Length; slot++)
                indices[slot] = Resolve(course.Songs[slot], course.Keys, out missing[slot]);
            int first = Array.FindIndex(indices, i => i >= 0);
            int keys = first < 0 ? course.Keys : charts[indices[first]].Metadata.Keys!.Value;
            var grade = new BmsGrade(-1 - rows.Count, course, indices, keys)
            {
                BuiltIn = rows.Count < BuiltIn.Value.Length, MissingSamples = missing
            };
            rows.Add(grade);
            if (!grade.Complete) continue;
            var parts = indices.Select((index, slot) => tracks[index]! with { Number = slot + 1 }).ToArray();
            var songs = parts.Select(t => new DanSong(0, t.DurationMs, t.Notes, 0, default, t.Title)).ToArray();
            var identity = (course.Mirror ? "mirror/" : "normal/") +
                string.Join("/", indices.Select(i => charts[i].Sha256 ?? charts[i].Metadata.BmsMd5));
            var rules = new DanRules(DanFamily.Bms, 0, new JudgementSource(null, null, keys).BmsStyle, DanPause.Never)
            {
                CourseId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..32],
                MirrorAllowed = course.Mirror
            };
            var definition = new DanDefinition(course.Series, course.Rank, rules, rows.Count, songs.Length);
            playable.Add(new(definition, "BMS", keys, parts, songs) { BmsId = grade.Id });
        }
        grades = rows.ToArray();
        Playable = playable.ToArray();
    }

    private static DanTrack? ReadTrack(int index, IndexedChart chart, HashSet<int> silent, CancellationToken token)
    {
        try
        {
            var notes = PlayFiles.ReadWithMusic(chart, token);
            if (notes == null) silent.Add(index);
            if (notes == null || notes.Count == 0) return null;
            return new(index, 0, chart.Metadata.Title, notes.EndMs, notes.Count,
                ChartPreview.Build(notes, notes.EndMs + 1d, token, includeTimes: false).Density);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException) { return null; }
    }

    public BmsGrade? Find(int id) => id < 0 && id >= -grades.Length ? grades[-1 - id] : null;
    private IEnumerable<BmsGrade> For(int keys) =>
        grades.Where(g => keys is 0 or Filter || keys == g.Keys);

    public IEnumerable<string> Series(int keys) => For(keys).Select(g => g.Course.Series).Distinct();

    public BmsGrade[] Missing(string query, int keys, string series)
    {
        string[] words = query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return For(keys).Where(g => !g.Complete && (series == "" || series == g.Course.Series) && g.Matches(words)).ToArray();
    }
}
