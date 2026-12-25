using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record LocalScore(string Chart, int Score, double Accuracy, int Combo, long Played, string Mods)
{
    // Old JSONL rows only have the six positional fields. Never infer settings from abbreviations.
    public ManiaModConfigurationEnvelope? Configuration { get; init; }
    public JudgementProfile? Judgement { get; init; }
    public string? JudgementLabel { get; init; }
    public string? JudgementFingerprint { get; init; }
    public string? Fingerprint { get; init; }
    public int Keys { get; init; }
    public int DurationMs { get; init; }
    public double Difficulty { get; init; }
    public string? Title { get; init; }
    public string? ReplayId { get; init; }
    [JsonIgnore]
    public string Grade => Accuracy switch
    {
        >= 1 => "SS", >= .95 => "S", >= .90 => "A", >= .80 => "B", >= .70 => "C", _ => "D"
    };
}

// Open on a worker. After that only the owner mutates the model. Immutable shelf snapshots
// can be read by a concurrent search. Serialize disk writes away from the game thread.
public sealed class SongHistory
{
    private sealed record Shelves(HashSet<string> Favourites, Dictionary<string, long> Recent);
    private readonly string shelfFile, scoreFile;
    private Shelves shelves = new([], []);
    private readonly Dictionary<string, List<LocalScore>> scores = [];
    private Task pending = Task.CompletedTask;
    private volatile string? error, scoreError;
    public IReadOnlySet<string> Favourites => shelves.Favourites;
    public IReadOnlyDictionary<string, long> Recent => shelves.Recent;
    public string? Error => scoreError ?? error;
    public string? ScoreError => scoreError;
    public Task FlushAsync() => pending;

    public SongHistory(string directory, CancellationToken token = default)
    {
        shelfFile = Path.Combine(directory, "shelves.json");
        scoreFile = Path.Combine(directory, "scores.jsonl");
        try
        {
            Directory.CreateDirectory(directory);
            if (File.Exists(shelfFile))
            {
                var saved = JsonSerializer.Deserialize<Shelves>(File.ReadAllText(shelfFile));
                if (saved is { Favourites: not null, Recent: not null }) shelves = saved;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { error = e.Message; }
        try
        {
            if (!File.Exists(scoreFile)) return;
            foreach (var line in File.ReadLines(scoreFile))
            {
                token.ThrowIfCancellationRequested();
                if (line.Length == 0) continue;
                try
                {
                    if (JsonSerializer.Deserialize<LocalScore>(line) is { Chart.Length: > 0, Accuracy: >= 0 and <= 1 } row)
                        Insert(row);
                }
                catch (JsonException) { /* Ignore a torn record without losing previous plays. */ }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e.Message; }
    }

    public static string Identity(IndexedChart chart) =>
        $"{(chart.OsuMd5 ?? chart.Sha256 ?? throw new InvalidDataException("Missing chart digest")).ToUpperInvariant()}-{chart.Metadata.DifficultyIndex}";

    public void Toggle(string key)
    {
        var favourites = new HashSet<string>(shelves.Favourites);
        if (!favourites.Add(key)) favourites.Remove(key);
        Save(shelves with { Favourites = favourites });
    }

    public void Played(string key)
    {
        var recent = new Dictionary<string, long>(shelves.Recent) { [key] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        if (recent.Count > 500) recent.Remove(recent.MinBy(pair => pair.Value).Key);
        Save(shelves with { Recent = recent });
    }

    public IReadOnlyList<LocalScore> For(string chart) =>
        scores.TryGetValue(chart, out var rows) ? rows : Array.Empty<LocalScore>();

    public IEnumerable<LocalScore> All => scores.Values.SelectMany(list => list);

    public void Record(LocalScore score)
    {
        Insert(score);
        Write(() => Append(score), isScore: true);
    }

    private void Append(LocalScore score)
    {
        var row = JsonSerializer.SerializeToUtf8Bytes(score);
        // An interruption can leave both a valid row without LF and a partial JSON object.
        // Keep either intact and isolate the new row under the same file handle.
        using var output = new FileStream(scoreFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (output.Length > 0)
        {
            output.Seek(-1, SeekOrigin.End);
            if (output.ReadByte() != '\n') output.WriteByte((byte)'\n');
        }
        output.Write(row);
        output.WriteByte((byte)'\n');
        output.Flush(true);
    }

    private void Insert(LocalScore score)
    {
        if (!scores.TryGetValue(score.Chart, out var rows)) scores.Add(score.Chart, rows = []);
        rows.Add(score);
    }

    private void Save(Shelves snapshot)
    {
        shelves = snapshot;
        Write(() =>
        {
            File.WriteAllText(shelfFile + ".tmp", JsonSerializer.Serialize(snapshot));
            File.Move(shelfFile + ".tmp", shelfFile, true);
        });
    }

    private void Write(Action action, bool isScore = false)
    {
        pending = pending.ContinueWith(_ =>
        {
            try
            {
                action();
                if (isScore) scoreError = null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                if (isScore) scoreError = e.Message;
                else error = e.Message;
            }
        }, TaskScheduler.Default);
    }
}
