using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// Pattern results count difficulties, the browser counts works. Keep one group per
// work across response boundaries and leave the first unseen work for the next page.
internal sealed class BmsPatternPage(ChartQuery query, ChartOffer? work = null)
{
    private readonly Dictionary<string, (ChartOffer Offer, List<ChartDifficulty> Maps)> groups = new();

    public int Count => groups.Count;

    public int Append(JsonElement rows)
    {
        int consumed = 0;
        foreach (var row in rows.Rows())
        {
            var parent = row.Field("bms");
            string id = parent.Text("id");
            int keys = row.Text("laneType") switch
            {
                "B_5K" => 5, "B_7K" => 7, "P_9K" => 9, "B_10K" => 10, "B_14K" => 14, _ => 0
            };
            double level = row.Number("playlevel");
            var file = row.Field("file");
            var bpm = row.Field("bpm");
            double low = bpm.Number("min"), high = bpm.Number("max");
            int notes = row.Integer("totalNotes");
            string extension = file.Text("extension").ToLowerInvariant();
            string name = Path.GetFileName(file.Text("name").Replace('\\', '/'));
            string label = row.Text("difficulty");
            if (BmsCatalog.ValidId(id) && keys != 0 && row.Text("packType") == "INCLUDED" &&
                (keys == 9 ? extension is ".pms" or ".bmson" : extension is ".bms" or ".bme" or ".bml" or ".bmson") &&
                query.Matches(keys, level, high, notes: notes, extension: extension, name: name, label: label) &&
                (work == null || work.Page?.Segments[^1] == id))
            {
                if (!groups.TryGetValue(id, out var group))
                {
                    if (groups.Count == ChartFeed.PageSize) break;
                    group = (work ?? new ChartOffer(ChartFormat.Bms, parent.Text("title"), row.Text("artist"),
                        row.Text("genre"), "", [], new Uri("https://bmssearch.net/bmses/" + id)) { PendingBmsId = id }, []);
                    groups.Add(id, group);
                }
                string digest = file.Text("hashSha256");
                group.Maps.Add(new(keys, level, 0, name, high, VariableBpm: low > 0 && low != high,
                    Notes: notes, Caption: label is "UNKNOWN" or "OTHER" ? "" : label,
                    Sha256: digest.Length == 64 && digest.All(char.IsAsciiHexDigit) ? digest : ""));
            }
            consumed++;
        }
        return consumed;
    }

    public ChartPage Finish(int next = -1) => new(groups.Values.Select(group => group.Offer with
    {
        Difficulties = group.Maps.ToArray(), Filtered = true, Listing = query.Listing
    }).ToArray(), next);
}
