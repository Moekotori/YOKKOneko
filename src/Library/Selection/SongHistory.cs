using System.Text.Json;

namespace YokkoNeko.Library.Selection;

public sealed record LocalScore(string Chart, int Score, double Accuracy, int Combo, long Played, string Mods)
{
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
    private volatile string? error;
    public IReadOnlySet<string> Favourites => shelves.Favourites;
    public IReadOnlyDictionary<string, long> Recent => shelves.Recent;
    public string? Error => error;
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

    public void Record(LocalScore score)
    {
        Insert(score);
        Write(() => File.AppendAllText(scoreFile, JsonSerializer.Serialize(score) + "\n"));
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

    private void Write(Action action)
    {
        pending = pending.ContinueWith(_ =>
        {
            try { action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e.Message; }
        }, TaskScheduler.Default);
    }
}
