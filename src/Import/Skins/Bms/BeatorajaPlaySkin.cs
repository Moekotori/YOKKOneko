using System.Text.Json;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Declarative play data only. A beatoraja lane array ends each side with its
// scratch. JSON destinations are measured from the lower edge of the screen.
internal static class BeatorajaPlaySkin
{
    private static readonly (string Field, BmsPart Part)[] Notes =
    [
        ("note", BmsPart.Tap), ("lnstart", BmsPart.Head), ("lnend", BmsPart.End),
        ("lnbody", BmsPart.Body), ("lnbodyActive", BmsPart.Active), ("lnactive", BmsPart.Active),
        ("hcnstart", BmsPart.HellHead), ("hcnend", BmsPart.HellEnd), ("hcnbody", BmsPart.HellBody),
        ("hcnbodyActive", BmsPart.HellActive), ("hcnactive", BmsPart.HellActive), ("mine", BmsPart.Mine)
    ];

    internal static JsonDocument Parse(string json) => JsonDocument.Parse(json,
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 48 });

    private static JsonElement Get(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var item) ? item : default;

    private static string Id(JsonElement item) => item.ValueKind is JsonValueKind.String or JsonValueKind.Number
        ? item.ToString() : "";

    private static int Number(JsonElement obj, string key, int fallback = 0)
    {
        var element = Get(obj, key);
        return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out double n)
            && n is >= -1000000 and <= 1000000 ? (int)Math.Round(n) : fallback;
    }

    private static IEnumerable<JsonElement> Items(JsonElement obj, string key) =>
        Get(obj, key) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];

    public static bool IsPlay(JsonElement root) => BmsSkinPlan.Keys(Number(root, "type", -1)) != 0 &&
        Get(Get(root, "note"), "note").ValueKind == JsonValueKind.Array;

    public static SkinDefinition Read(SkinSource source, string path, CancellationToken token)
    {
        try
        {
            string text = source.IndexedText(path);
            using var doc = path.EndsWith(".luaskin", StringComparison.OrdinalIgnoreCase)
                ? BeatorajaLua.Read(text, token) : Parse(text);
            return Convert(source, path, doc.RootElement);
        }
        catch (JsonException e) { throw new InvalidDataException("issue.skin.index", e); }
    }

    private static SkinDefinition Convert(SkinSource source, string path, JsonElement root)
    {
        if (!IsPlay(root)) throw new InvalidDataException("issue.skin.notes");
        var plan = new BmsSkinPlan(source, path)
        {
            Type = Number(root, "type"), Name = Id(Get(root, "name")), Author = Id(Get(root, "author")),
            Width = Number(root, "w", 1280), Height = Number(root, "h", 720)
        };
        int keys = BmsSkinPlan.Keys(plan.Type), side = keys is 10 or 14 ? keys / 2 + 1 : keys + 1;
        int count = keys == 9 ? 9 : keys is 10 or 14 ? 2 * side : side;
        int Control(int i) => i / side * 10 + (i + 1) % side;
        var sources = new Dictionary<string, string>();
        foreach (var item in Items(root, "source"))
            sources.TryAdd(Id(Get(item, "id")), Id(Get(item, "path")));
        var images = new Dictionary<string, JsonElement>();
        foreach (var image in Items(root, "image"))
            images.TryAdd(Id(Get(image, "id")), image);
        var note = Get(root, "note");
        foreach (var (field, part) in Notes)
        {
            int index = 0;
            foreach (var element in Items(note, field).Take(count))
            {
                int lane = Control(index++);
                if (!images.TryGetValue(Id(element), out var image) ||
                    !sources.TryGetValue(Id(Get(image, "src")), out string? file)) continue;
                plan.Add(lane, part, plan.Files.Resolve(path, file),
                    new(Number(image, "x"), Number(image, "y"), Number(image, "w", -1), Number(image, "h", -1)),
                    Number(image, "divx", 1), Number(image, "divy", 1), Number(image, "cycle"));
            }
        }
        BmsBox Bounds(JsonElement obj, bool column = false)
        {
            int h = Number(obj, "h"), y = plan.Height - Number(obj, "y");
            return new(Number(obj, "x"), column ? y : y - h, Number(obj, "w"), h);
        }
        int at = 0;
        foreach (var dst in Items(note, "dst").Take(count)) plan.Position(Control(at++), Bounds(dst, true));
        string bga = Id(Get(Get(root, "bga"), "id"));
        if (bga.Length > 0)
        {
            foreach (var destination in Items(root, "destination"))
            {
                if (Id(Get(destination, "id")) != bga) continue;
                if (Bounds(Items(destination, "dst").FirstOrDefault()) is { Width: > 0, Height: > 0 } box)
                    plan.Screen = box;
                break;
            }
        }
        return plan.Finish("beatoraja");
    }
}
