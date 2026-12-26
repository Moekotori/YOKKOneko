using System.Globalization;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.BmsonData;

namespace YokkoNeko.Import;

internal static class BmsonReader
{
    public static ChartMetadata Read(ReadOnlySpan<byte> bytes, ChartBody? body, CancellationToken token)
    {
        if (bytes.StartsWith("\uFEFF"u8)) bytes = bytes[3..];
        try
        {
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
                { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 });
            using var json = JsonDocument.ParseValue(ref reader);
            if (reader.Read()) throw new InvalidDataException("BMSON 文件包含多份文档");
            return Parse(json.RootElement, body, token);
        }
        catch (JsonException ex) { throw new InvalidDataException("无效的 BMSON JSON", ex); }
    }

    private static ChartMetadata Parse(JsonElement root, ChartBody? body, CancellationToken token)
    {
        var info = Field(root, "info");
        if (info.ValueKind != JsonValueKind.Object) throw new InvalidDataException("BMSON 缺少 info");
        var mode = Text(info, "mode_hint")?.ToLowerInvariant() ?? "beat-7k";
        int keys = mode switch
        {
            "beat-7k" => 7, "beat-5k" or "popn-5k" => 5, "beat-10k" => 10, "beat-14k" => 14, "popn-9k" => 9,
            "beat-4k" => 4, _ => throw new InvalidDataException("不支持的 BMSON 键型")
        };
        if (body != null) body.HoldMode = Pulse(info, "ln_type") switch
            { 2 => BmsHoldMode.Charge, 3 => BmsHoldMode.HellCharge, _ => BmsHoldMode.Normal };
        var clock = new BmsonTiming(root, info, token);
        var notes = new BmsonNotes(keys, mode.StartsWith("popn-", StringComparison.Ordinal), clock, body, token);
        notes.Read(root);
        double end = clock.Time(notes.Last);
        if (body != null)
        {
            body.Timing = clock.Build(notes.Last);
            if (body.ReadStoryboard && Field(root, "bga") is { ValueKind: JsonValueKind.Object } bga)
                body.Storyboard = Visuals(bga, clock, end, token);
        }
        string? level = Field(info, "level").ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? Value(info, "level").ToString(CultureInfo.InvariantCulture) : null;
        string author = string.Join(", ", Items(info, "subartists").Where(x => x.ValueKind == JsonValueKind.String)
            .Select(x => x.GetString()));
        string artist = Text(info, "artist") ?? "Unknown";
        // Map relative widths to the nearest supported BMS rank. Legacy values use rank IDs.
        double rank = Value(info, "judge_rank", 100, "judgeRank");
        return new ChartMetadata(ChartFormat.Bms, Text(info, "title") ?? "Untitled", artist,
            author.Length == 0 ? artist : author,
            Text(info, "chart_name") ?? Text(info, "subtitle") ?? (level == null ? $"{keys}K" : $"Level {level}"),
            keys, notes.Count, notes.Holds, clock.InitialBpm, Math.Round(end, MidpointRounding.AwayFromZero), null,
            Text(info, "back_image") ?? Text(info, "eyecatch_image") ?? Text(info, "banner_image"),
            PreviewName: Text(info, "preview_music"), HasScratch: notes.HasScratch, PlayLevel: level)
        {
            BmsRank = rank < 0 ? -1 : rank < 5 ? (int)rank : (int)Math.Clamp(Math.Round(rank / 25) - 1, 0, 4),
            HasBmsSamples = notes.HasAudio, ScratchCount = notes.Scratches, ScratchHolds = notes.ScratchHolds
        };
    }

    private static Storyboard? Visuals(JsonElement bga, BmsonTiming clock, double end, CancellationToken token)
    {
        var names = new Dictionary<int, string?>();
        foreach (var row in Items(bga, "bga_header", "bgaHeader"))
            names[Pulse(row, "id", "ID")] = Text(row, "name");
        var images = new BmsImages();
        Add(4, "bga_events", "bgaNotes");
        Add(7, "layer_events", "layerNotes");
        Add(6, "poor_events", "poorNotes");
        return images.Build(end + 3000);

        void Add(int channel, string name, string old)
        {
            foreach (var item in Items(bga, name, old).OrderBy(x => Pulse(x)))
            {
                token.ThrowIfCancellationRequested();
                images.Add(channel, clock.Time(Pulse(item)), names.GetValueOrDefault(Pulse(item, "id", "ID")));
            }
        }
    }
}
