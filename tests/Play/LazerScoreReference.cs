using System.Text.Json;
using Realms;

// Use the saved score as an independent reference, not the game's .osr parser.
internal sealed record LazerScoreReference(double Accuracy, int MaxCombo, int[] Counts, int Combo,
    bool Legacy, int Version)
{
    private static readonly string[] Grades = ["perfect", "great", "good", "ok", "meh", "miss"];

    public static Dictionary<string, LazerScoreReference> Read(string path)
    {
        using var db = Realm.GetInstance(new RealmConfiguration(path) { IsReadOnly = true, IsDynamic = true });
        var results = new Dictionary<string, LazerScoreReference>(StringComparer.OrdinalIgnoreCase);
        foreach (var score in db.DynamicApi.All("Score").Filter("DeletePending == false AND Ruleset.ShortName == 'mania'"))
        {
            var data = score.DynamicApi;
            foreach (var entry in data.GetList<IEmbeddedObject>("Files"))
            {
                var file = entry.DynamicApi;
                if (!file.Get<string>("Filename").EndsWith(".osr", StringComparison.OrdinalIgnoreCase)) continue;
                string id = file.Get<IRealmObject>("File").DynamicApi.Get<string>("Hash");
                string json = data.Get<string>("Statistics");
                var stats = JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? throw new InvalidDataException(json);
                var counts = Grades.Select(key => stats.GetValueOrDefault(key)).ToArray();
                if (counts.Sum() == 0) throw new InvalidDataException($"No hit results in {json}");
                results.Add(id, new(data.Get<double>("Accuracy"), data.Get<int>("MaxCombo"), counts,
                    data.Get<int>("Combo"), data.Get<bool>("IsLegacyScore"), data.Get<int>("TotalScoreVersion")));
            }
        }
        return results;
    }
}
