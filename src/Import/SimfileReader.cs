using System.Text;
using YokkoNeko.Core;

namespace YokkoNeko.Import;

internal static class SimfileReader
{
    private sealed class Block
    {
        public readonly Dictionary<string, string> Fields = new(StringComparer.OrdinalIgnoreCase);
        public string? Rows;
    }

    public static IReadOnlyList<ChartMetadata> Read(string text, int? selected, ChartBody? body,
        CancellationToken token, Action<string>? warning, bool ssc)
    {
        var song = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var blocks = new List<Block>();
        Block? local = null;
        foreach (var (key, value) in Tags(text, token))
        {
            if (key == "NOTEDATA")
            {
                local = new();
                blocks.Add(local);
            }
            else if (key is "NOTES" or "NOTES2")
            {
                if (local != null) local.Rows = value;
                else
                {
                    var block = new Block();
                    blocks.Add(block);
                    var fields = value.Split(':', 6, StringSplitOptions.TrimEntries);
                    if (fields.Length != 6) continue;
                    block.Fields["STEPSTYPE"] = fields[0];
                    block.Fields["DESCRIPTION"] = Unescape(fields[1]);
                    block.Fields["DIFFICULTY"] = fields[2];
                    block.Fields["METER"] = fields[3];
                    block.Rows = fields[5];
                }
            }
            else (local?.Fields ?? song)[key] = Unescape(value);
            if (blocks.Count > 1024) throw new InvalidDataException("issue.sim.difficulties");
        }

        if (blocks.Count == 0) throw new InvalidDataException("issue.sim.chart");
        bool legacyWarps = ssc && double.TryParse(song.GetValueOrDefault("VERSION"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double version)
            && version is >= 0 and < .7;
        var result = new List<ChartMetadata>();
        InvalidDataException? firstError = null;
        SimfileTiming? shared = null;
        for (int index = 0; index < blocks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (selected != null && selected != index) continue;
            try
            {
                var block = blocks[index];
                var fields = block.Fields;
                string? Get(string key)
                {
                    var value = fields.GetValueOrDefault(key);
                    if (string.IsNullOrWhiteSpace(value)) value = song.GetValueOrDefault(key);
                    return string.IsNullOrWhiteSpace(value) ? null : value;
                }

                if (block.Rows == null) throw new InvalidDataException("issue.sim.rows");
                int keys = SimfileRows.Width(block.Rows);
                if (!ChartMetadata.PlayableManiaKeys(keys) ||
                    Get("STEPSTYPE")?.StartsWith("lights-", StringComparison.OrdinalIgnoreCase) == true) continue;
                var timing = SimfileTiming.HasLocal(fields)
                    ? SimfileTiming.Parse(song, fields, token, legacyWarps)
                    : shared ??= SimfileTiming.Parse(song, null, token, legacyWarps);
                var summary = SimfileRows.Parse(block.Rows, keys, timing, body, Get("KEYSOUNDS"), token);
                string? description = Get("DESCRIPTION");
                string? level = Get("METER");
                string label = $"{Get("DIFFICULTY")} {level}".Trim();
                string difficulty = Get("CHARTNAME") ?? (label.Length > 0 ? label : description ?? $"{keys}K");
                string title = $"{Get("TITLE")} {Get("SUBTITLE")}".Trim();
                string? artist = Get("ARTIST");
                string? roman = Get("TITLETRANSLIT");
                string? romanArtist = Get("ARTISTTRANSLIT");
                if (roman != null) roman = $"{roman} {Get("SUBTITLETRANSLIT")}".Trim();
                result.Add(new(ChartFormat.Etterna, roman ?? (title.Length == 0 ? "Untitled" : title),
                    romanArtist ?? artist ?? "Unknown", Get("CREDIT") ?? description ?? "Unknown", difficulty,
                    keys, summary.Count, summary.Holds, timing.Grid.InitialBpm, summary.End,
                    Get("MUSIC"), Get("BACKGROUND") ?? Get("BANNER") ?? Get("JACKET"),
                    Preview(Get("SAMPLESTART")), Get("PREVIEW"), roman == null ? null : title,
                    romanArtist == null ? null : artist, PlayLevel: level, PlayableLengthMs: summary.Length,
                    DifficultyIndex: index)
                {
                    ReplayKey = summary.ReplayKey,
                    SimfileSampleTrack = Get("MUSIC") == null && Get("KEYSOUNDS") != null
                });
            }
            catch (InvalidDataException ex) when (selected == null)
            {
                // A broken edit in a pack must not hide the other charts or shift their IDs.
                firstError ??= ex;
                warning?.Invoke(Issue.With("issue.sim.difficulty", $"{index + 1}",
                    Issue.FromMessage(ex.Message) ?? "issue.system.data"));
            }
        }
        if (result.Count == 0 && firstError != null && warning == null) throw firstError;
        return result;
    }

    private static int? Preview(string? value)
    {
        if (value == null) return null;
        double seconds = 0;
        foreach (var part in value.Split(':'))
        {
            if (!double.TryParse(part, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double number)) return null;
            seconds = seconds * 60 + number;
        }
        return seconds is >= 0 and <= 86_400 ? (int)Math.Round(seconds * 1000) : null;
    }

    // MSD allows multiple tags per line, escaped separators and comments inside #NOTES.
    private static IEnumerable<(string Key, string Value)> Tags(string text, CancellationToken token)
    {
        var value = new StringBuilder();
        string? key = null;
        bool reading = false;
        for (int i = 0; i < text.Length; i++)
        {
            if ((i & 4095) == 0) token.ThrowIfCancellationRequested();
            char c = text[i];
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                int next = text.IndexOfAny(['\r', '\n'], i + 2);
                if (next < 0) break;
                i = next - 1;
                continue;
            }
            if (!reading)
            {
                if (c == '#') { reading = true; key = null; value.Clear(); }
                continue;
            }
            if (c == '\\' && i + 1 < text.Length && text[i + 1] is ';' or ':' or '#' or '/' or '\\')
            {
                char escaped = text[++i];
                value.Append(escaped == ':' ? '\u0001' : escaped);
            }
            else if (c == ':' && key == null)
            {
                key = value.ToString().Trim().ToUpperInvariant();
                value.Clear();
            }
            else if (c == ';')
            {
                if (!string.IsNullOrEmpty(key)) yield return (key, value.ToString().Trim());
                reading = false;
            }
            else value.Append(c);
        }
        if (reading && key != null) yield return (key, value.ToString().Trim());
    }

    private static string Unescape(string value) => value.Replace('\u0001', ':');
}
