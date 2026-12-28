using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class MalodyReader
{
    public static ChartMetadata? Read(ReadOnlySpan<byte> bytes, ChartBody? body, CancellationToken token)
    {
        if (bytes.StartsWith("\uFEFF"u8)) bytes = bytes[3..];
        try
        {
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
                { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 });
            using var document = JsonDocument.ParseValue(ref reader);
            if (reader.Read()) throw new InvalidDataException("issue.malody.documents");
            return Parse(document.RootElement, body, token);
        }
        catch (JsonException ex) { throw new InvalidDataException("issue.malody.json", ex); }
    }

    private static ChartMetadata? Parse(JsonElement root, ChartBody? body, CancellationToken token)
    {
        var meta = Field(root, "meta");
        var song = Field(meta, "song");
        var notes = Field(root, "note");
        if (meta.ValueKind != JsonValueKind.Object || notes.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("issue.malody.fields");
        if (Int(meta, "mode", 0) != 0) return null;

        var changes = new BeatEvents();
        foreach (var item in Items(root, "time"))
        {
            token.ThrowIfCancellationRequested();
            var point = changes.At(Beat(Field(item, "beat")));
            point.Bpm = Number(Field(item, "bpm"));
        }
        foreach (var item in Items(root, "effect"))
        {
            token.ThrowIfCancellationRequested();
            if (!Has(item, "beat")) continue;
            var point = changes.At(Beat(Field(item, "beat")));
            if (Has(item, "scroll")) point.Scroll = Number(Field(item, "scroll"));
            else if (Has(item, "sv")) point.Scroll = Number(Field(item, "sv"));
            if (Has(item, "jump")) point.Jump += Number(Field(item, "jump"));
            if (Has(item, "sign") && Number(Field(item, "sign")) is > 0 and var sign)
                point.BarBeats = 4 * sign;
        }
        var timeline = changes.Build(token);
        // The last song cue is the backing track. Earlier sound cues remain scheduled samples.
        int index = 0, songIndex = -1, highest = -1;
        JsonElement bgm = default;
        foreach (var note in notes.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            if (Has(note, "column")) highest = Math.Max(highest, Int(note, "column", -1));
            else if (Int(note, "type", 0) == 1 && Text(note, "sound") != null)
                (songIndex, bgm) = (index, note);
            index++;
        }
        int keys = Int(Field(meta, "mode_ext"), "column", highest >= 4 ? highest + 1 : 4);
        if (keys is not (4 or 7)) return null;
        double offset = -(Has(bgm, "beat") ? timeline.Time(Beat(Field(bgm, "beat"))) : 0)
                        - Optional(bgm.ValueKind == JsonValueKind.Undefined ? meta : bgm, "offset", 0);
        var summary = new NoteSummary(body, keys);
        double lastBeat = 0;
        index = 0;
        foreach (var note in notes.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            if (index++ == songIndex) continue;
            double start = Beat(Field(note, "beat"));
            double ms = timeline.Time(start) + offset;
            int volume = (int)Math.Round(Math.Clamp(Optional(note, "vol", 100), 0, 100));
            if (!Has(note, "column"))
            {
                body?.Cue(ms + Optional(note, "offset", 0), Text(note, "sound"), volume);
                continue;
            }
            double end = Has(note, "endbeat") ? Beat(Field(note, "endbeat")) : start;
            lastBeat = Math.Max(lastBeat, end);
            int layer = volume > 0 ? body?.Layer(Text(note, "sound"), volume) ?? 0 : 0;
            summary.Add(Int(note, "column", -1), ms, timeline.Time(end) + offset, NoteSummary.Color(start),
                new HitSample(0, 0, 0, (byte)volume) { Layer = layer, Muted = volume == 0 });
        }
        if (body != null) body.Timing = timeline.Timing(offset, lastBeat);
        int preview = Int(meta, "preview", -1);
        // Offline charts can carry private text IDs that are not online catalogue IDs.
        static int? OnlineId(JsonElement item) =>
            int.TryParse(Field(item, "id").ToString(), out int id) && id > 0 ? id : null;
        return new(ChartFormat.Malody, Text(song, "title") ?? Text(meta, "title") ?? "Untitled",
            Text(song, "artist") ?? Text(meta, "artist") ?? "Unknown", Text(meta, "creator") ?? "Unknown",
            Text(meta, "version") ?? $"{keys}K", keys, summary.Count, summary.Holds, timeline.InitialBpm,
            summary.End, Text(bgm, "sound") ?? Text(meta, "audio"), Text(meta, "background"),
            preview < 0 ? null : preview, TitleUnicode: Text(song, "titleorg"), ArtistUnicode: Text(song, "artistorg"),
            BeatmapId: OnlineId(meta), BeatmapSetId: OnlineId(song), PlayableLengthMs: summary.Length);
    }

    private static JsonElement Field(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) ? value : default;

    private static bool Has(JsonElement item, string name) =>
        Field(item, name).ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);

    private static IEnumerable<JsonElement> Items(JsonElement root, string name)
    {
        var value = Field(root, name);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
    }

    private static string? Text(JsonElement item, string name)
    {
        var value = Field(item, name);
        string? text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static double Optional(JsonElement item, string name, double fallback) =>
        Has(item, name) ? Number(Field(item, name)) : fallback;

    private static int Int(JsonElement item, string name, int fallback)
    {
        double value = Optional(item, name, fallback);
        if (value != (int)value) throw new InvalidDataException(Issue.With("issue.malody.integer", name));
        return (int)value;
    }

    private static double Number(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetDouble(out double n) && double.IsFinite(n) => n,
        JsonValueKind.String => ChartReader.Number(value.GetString()),
        _ => throw new InvalidDataException("issue.malody.value")
    };

    private static double Beat(JsonElement beat)
    {
        if (beat.ValueKind != JsonValueKind.Array || beat.GetArrayLength() != 3 || Number(beat[2]) is not (> 0 and var d))
            throw new InvalidDataException("issue.malody.beat");
        double result = Number(beat[0]) + Number(beat[1]) / d;
        if (!double.IsFinite(result) || Math.Abs(result) > 10_000_000)
            throw new InvalidDataException("issue.malody.range");
        return result;
    }
}
