using System.Text.Json;
using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.BmsonData;

namespace YokkoNeko.Import;

internal static class BmsonBga
{
    public static Storyboard? Read(JsonElement bga, BmsonTiming clock, Func<string, string?>? resolve,
        CancellationToken token)
    {
        var names = new Dictionary<int, string?>();
        foreach (var row in Rows("bga_header", "bgaHeader"))
        {
            token.ThrowIfCancellationRequested();
            if (Index(Field(row, "id", "ID"), out int id)) names[id] = Text(row, "name");
        }
        // Unlike classic BMS, a black pixel is opaque unless the file provides alpha.
        var images = new BmsImages(resolve);
        Add(BgaPlane.Base, "bga_events", "bgaNotes");
        Add(BgaPlane.Layer, "layer_events", "layerNotes");
        Add(BgaPlane.Poor, "poor_events", "poorNotes");
        return images.Build();

        IEnumerable<JsonElement> Rows(string name, string old)
        {
            var rows = Field(bga, name, old);
            return rows.ValueKind == JsonValueKind.Array && rows.GetArrayLength() <= 250_000
                ? rows.EnumerateArray() : [];
        }

        void Add(BgaPlane plane, string name, string old)
        {
            // Incomplete optional records must not break the playable sound channels.
            var byPulse = new Dictionary<int, int>();
            foreach (var item in Rows(name, old))
            {
                token.ThrowIfCancellationRequested();
                if (Index(Field(item, "y"), out int y) && Index(Field(item, "id", "ID"), out int id))
                    byPulse[y] = id;
            }
            foreach (var (y, id) in byPulse.OrderBy(p => p.Key))
            {
                token.ThrowIfCancellationRequested();
                double at;
                try { at = clock.Time(y); }
                catch (InvalidDataException) { continue; }
                images.Add(plane, at, names.GetValueOrDefault(id));
            }
        }
    }

    private static bool Index(JsonElement value, out int index)
    {
        index = 0;
        return (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out index) ||
            value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out index)) && index >= 0;
    }
}
