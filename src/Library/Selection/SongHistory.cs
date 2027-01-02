using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;

namespace YokkoNeko.Library.Selection;

public sealed record LocalScore(string Chart, int Score, double Accuracy, int Combo, long Played, string Mods)
{
    // Old JSONL rows only have the six positional fields. Never infer settings from abbreviations.
    public ManiaModConfigurationEnvelope? Configuration { get; init; }
    public JudgementProfile? Judgement { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? O2JamScore { get; init; }
    public string? JudgementLabel { get; init; }
    public string? JudgementFingerprint { get; init; }
    public string? Fingerprint { get; init; }
    public int Keys { get; init; }
    public int DurationMs { get; init; }
    public double Difficulty { get; init; }
    // Pre-Rebirth rows were always scored with the original Neko estimate.
    public StarAlgorithm StarSystem { get; init; } = StarAlgorithm.Neko;
    public PatternSkill? Pattern { get; init; }
    // Overall followed by all seven axes. Never substitute a chart's MSD for an SSR.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? Ssr515 { get; init; }
    // Legacy 7K scores used a six-column projection. Keep their raw results,
    // but only aggregate a contribution calculated with the current fingering.
    public const int SharedThumbRevision = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ThumbRevision { get; init; }
    internal bool LegacySeven => Keys == 7 && ThumbRevision != SharedThumbRevision;
    public double? FixedRate { get; init; }

    // Do not infer rate from the abbreviations in a legacy result.
    public double? PlaybackRate()
    {
        if (FixedRate is double rate) return rate;
        if (Configuration == null || Fingerprint == null) return null;
        try
        {
            var mods = ManiaModConfigurationCodec.Restore(Configuration);
            return !mods.HasDynamicRate && !mods.IsAutomation && mods.Fingerprint == Fingerprint
                ? mods.PlaybackRate : null;
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException
            or FormatException or OverflowException or NotSupportedException) { return null; }
    }

    public double HoldRatio { get; init; }
    public string? Title { get; init; }
    public string? ReplayId { get; init; }
    // Only awarded for a complete, eligible manual challenge. Older scores
    // cannot prove whether a pause occurred and never unlock a course.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DanClear { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DanSongMark[]? DanSongs { get; init; }
    [JsonIgnore]
    public string Grade => GradeFor(Accuracy);
    public static string GradeFor(double accuracy) => accuracy switch
    {
        >= 1 => "SS", >= .95 => "S", >= .90 => "A", >= .80 => "B", >= .70 => "C", _ => "D"
    };
}

// Open on a worker. After that only the owner mutates the model. Immutable shelf snapshots
// can be read by a concurrent search. Serialize disk writes away from the game thread.
public sealed class SongHistory
{
    public AttemptHeat Attempts { get; }
    public void RecordAttempt(string identity, int keys, int timeMs, bool failed) =>
        Write(() => Attempts.Append(identity, keys, timeMs, failed));

    private readonly ShelfStore store;
    private readonly string scoreFile;
    internal string Root => Path.GetDirectoryName(scoreFile)!;
    private SongShelves shelves;
    internal SongShelves Shelves => shelves;
    private readonly Dictionary<string, List<LocalScore>> scores = [];
    private Task pending = Task.CompletedTask;
    private bool removing;
    private volatile string? error, scoreError;
    public IReadOnlySet<string> Favourites => shelves.Favourites;
    public IReadOnlyDictionary<string, long> Recent => shelves.Recent;
    public string? Error => scoreError ?? error ?? store.Notice;
    public string? ScoreError => scoreError;
    public Task FlushAsync() => pending;

    public SongHistory(string directory, CancellationToken token = default)
    {
        Attempts = new(directory);
        store = new(directory);
        shelves = store.Load();
        scoreFile = Path.Combine(directory, "scores.jsonl");
        try
        {
            if (!File.Exists(scoreFile)) return;
            foreach (var line in File.ReadLines(scoreFile))
            {
                token.ThrowIfCancellationRequested();
                if (ScoreLog.Parse(line) is { } row) Insert(row);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = Runtime.FailureReason.Describe(e); }
    }

    public static string Identity(IndexedChart chart)
    {
        var digest = chart.OsuMd5 ?? chart.Sha256 ?? throw new InvalidDataException("issue.chart.digest");
        return $"{digest.ToUpperInvariant()}-{chart.Metadata.DifficultyIndex}";
    }

    // Restoration needs one lookup per snapshot. Parse once instead of constructing
    // and uppercasing an identity string for every difficulty along the way.
    public static int Find(IndexedChart[] charts, string? identity, CancellationToken token)
    {
        int dash = identity?.LastIndexOf('-') ?? -1;
        if (dash <= 0 || !int.TryParse(identity.AsSpan(dash + 1), out int difficulty)) return -1;
        var digest = identity.AsSpan(0, dash);
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var chart = charts[i];
            if (chart.Metadata.DifficultyIndex == difficulty &&
                digest.Equals(chart.OsuMd5 ?? chart.Sha256, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    public IEnumerable<string> CollectionNames => shelves.Collections.Keys.Order(StringComparer.OrdinalIgnoreCase);

    public System.Collections.Immutable.ImmutableList<SavedPracticeRange> PracticeFor(string identity) =>
        shelves.Practice.GetValueOrDefault(identity) ?? [];

    public bool EditPractice(string identity, SavedPracticeRange range, bool remove)
    {
        if (!range.Valid || string.IsNullOrEmpty(identity)) return false;
        var ranges = PracticeFor(identity);
        range = range.Normalize();
        int index = ranges.FindIndex(item => item.From == range.From && item.To == range.To);
        if (remove)
        {
            if (index < 0) return false;
            ranges = ranges.RemoveAt(index);
        }
        else if (index < 0) ranges = ranges.Insert(0, range);
        else
        {
            if (ranges[index] == range) return false;
            ranges = ranges.SetItem(index, range);
        }
        return Save(shelves with { Practice = ranges.IsEmpty ? shelves.Practice.Remove(identity)
            : shelves.Practice.SetItem(identity, ranges) });
    }

    internal bool SaveGoals(System.Collections.Immutable.ImmutableList<TrainingGoal> goals) =>
        Save(shelves with { Goals = goals });
    internal bool SaveDanPractice(string key, DanSongBest best) =>
        Save(shelves with { DanPractice = shelves.DanPractice.SetItem(key, best) });
    public string? RaceReplay(IndexedChart chart) => shelves.RaceReplays.GetValueOrDefault(Identity(chart));

    public void ToggleRaceReplay(IndexedChart chart, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var key = Identity(chart);
        var saved = shelves.RaceReplays;
        Save(shelves with { RaceReplays = saved.GetValueOrDefault(key) == path ? saved.Remove(key) : saved.SetItem(key, path) });
    }

    public bool? SvOverride(IndexedChart chart)
    {
        var labels = shelves.SvOverrides;
        return !labels.IsEmpty && labels.TryGetValue(Identity(chart), out bool value) ? value : null;
    }

    public void SetSvOverride(IndexedChart chart, bool? value)
    {
        var labels = shelves.SvOverrides;
        var key = Identity(chart);
        var next = value is bool mark ? labels.SetItem(key, mark) : labels.Remove(key);
        if (next != labels) Save(shelves with { SvOverrides = next });
    }

    public bool Contains(string name, IndexedChart chart) =>
        shelves.Collections.TryGetValue(name, out var members) && members.Contains(Identity(chart));

    // Empty source creates a collection with the current difficulty. Empty destination deletes one.
    public bool EditCollection(string name, string next, IndexedChart chart)
    {
        var groups = shelves.Collections;
        next = next.Trim();
        if (next.Length > 128 || next.Any(char.IsControl) || name.Length + next.Length == 0 ||
            name != next && groups.Keys.Any(k => k != name && k.Equals(next, StringComparison.OrdinalIgnoreCase))) return false;
        if (name == "")
            groups = groups.Add(next, System.Collections.Immutable.ImmutableHashSet.Create(Identity(chart)));
        else if (!groups.TryGetValue(name, out var members)) return false;
        else if (name == next)
        {
            var id = Identity(chart);
            groups = groups.SetItem(name, members.Contains(id) ? members.Remove(id) : members.Add(id));
        }
        else
        {
            groups = groups.Remove(name);
            if (next != "") groups = groups.Add(next, members);
        }
        return Save(shelves with { Collections = groups });
    }

    public void Toggle(string key) => Save(shelves.Toggle(key));
    public void Played(string key) => Save(shelves.Played(key));
    public bool Liked(SongIndex index, int groupId) => shelves.Favourites.Contains(shelves.Key(index, groupId));

    public bool Toggle(SongIndex index, int groupId)
    {
        var key = shelves.Key(index, groupId);
        Save(shelves.Toggle(key).Link(index, groupId, key));
        return shelves.Favourites.Contains(key);
    }

    public void Played(SongIndex index, int groupId)
    {
        var key = shelves.Key(index, groupId);
        Save(shelves.Played(key).Link(index, groupId, key));
    }

    public IReadOnlyList<LocalScore> For(string chart) =>
        scores.TryGetValue(chart, out var rows) ? rows : Array.Empty<LocalScore>();

    internal LocalScore[] Snapshot(string chart)
    {
        lock (scores) return scores.TryGetValue(chart, out var rows) ? rows.ToArray() : [];
    }

    public IEnumerable<LocalScore> All => scores.Values.SelectMany(list => list);

    public int ScoreOrdinal(LocalScore score) =>
        scores.TryGetValue(score.Chart, out var rows) ? rows.FindIndex(row => ReferenceEquals(row, score)) : -1;

    public IReadOnlySet<string>? RemovedRecordings(IndexedChart chart) =>
        shelves.RemovedRecordings.GetValueOrDefault(Identity(chart));

    public async Task<bool> RemoveRecordAsync(IndexedChart chart, LocalScore? score, string? recording)
    {
        string key = Identity(chart);
        if (removing || score != null && score.Chart != key) return false;
        int ordinal = score == null ? -1 : ScoreOrdinal(score);
        if (score != null && ordinal < 0 || score == null && string.IsNullOrEmpty(recording)) return false;
        string? name = score == null ? Path.GetFileName(recording) :
            string.IsNullOrEmpty(score.ReplayId) ? null : score.ReplayId + ".ynr";
        var previous = shelves;
        if (name != null)
        {
            if (!store.Writable || score == null && RemovedRecordings(chart)?.Contains(name) == true) return false;
            shelves = shelves.WithoutRecording(key, name, recording);
        }
        var next = shelves;
        void SaveRemoval()
        {
            if (name == null) return;
            if (!store.Writable) throw new IOException("issue.shelves.readonly");
            store.Save(next);
        }
        // The writer must finish before changing personal bests. Publish the replay
        // exclusion first so a removed score cannot return as an orphaned recording.
        removing = true;
        bool saved;
        try
        {
            saved = await Write(() =>
            {
                if (score == null) SaveRemoval();
                else ScoreLog.Remove(scoreFile, score, ordinal, SaveRemoval);
            });
        }
        finally { removing = false; }
        if (!saved)
        {
            if (ReferenceEquals(shelves, next)) shelves = previous;
            return false;
        }
        if (score != null)
        {
            lock (scores) scores[key].RemoveAt(ordinal);
        }
        return true;
    }

    public void Record(LocalScore score)
    {
        lock (scores) Insert(score);
        Write(() => ScoreLog.Append(scoreFile, score), isScore: true);
    }

    private void Insert(LocalScore score)
    {
        if (!scores.TryGetValue(score.Chart, out var rows)) scores.Add(score.Chart, rows = []);
        rows.Add(score);
    }

    private bool Save(SongShelves snapshot)
    {
        if (!store.Writable) return false;
        shelves = snapshot;
        Write(() => store.Save(snapshot));
        return true;
    }

    private Task<bool> Write(Action action, bool isScore = false)
    {
        var task = pending.ContinueWith(_ =>
        {
            try
            {
                action();
                if (isScore) scoreError = null;
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or System.Text.DecoderFallbackException)
            {
                if (isScore) scoreError = Runtime.FailureReason.Describe(e);
                else error = Runtime.FailureReason.Describe(e);
                return false;
            }
        }, TaskScheduler.Default);
        pending = task;
        return task;
    }
}
