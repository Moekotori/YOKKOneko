using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

// beatoraja ReplayData: a gzipped JSON object containing a second, URL-safe
// Base64/gzip stream of signed key numbers and little-endian microseconds.
internal static class BeatorajaReplay
{
    public static ReplayRecording Read(Stream source, CancellationToken token)
    {
        using var zip = new GZipStream(source, CompressionMode.Decompress, true);
        using var document = JsonDocument.Parse(Expand(zip, token), new() { MaxDepth = 24 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("issue.beatoraja.single");
        string? hash = root.GetProperty("sha256").GetString();
        if (hash is not { Length: 64 } || !hash.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("issue.beatoraja.digest");
        string player = root.TryGetProperty("player", out var name) ? name.GetString() ?? "" : "";
        long played = root.TryGetProperty("date", out var date) ? date.GetInt64() : 0;
        int Option(string key, int fallback = 0) => root.TryGetProperty(key, out var value) ? value.GetInt32() : fallback;
        bool ArraySet(string key) => root.TryGetProperty(key, out var a) &&
            a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0;
        int left = Option("randomoption"), right = Option("randomoption2");
        if (left is < 0 or > 3 || right is < 0 or > 3 || Option("doubleoption") != 0 ||
            Option("sevenToNinePattern") != 0 || Option("keyModeConvert", -1) > 0 ||
            ArraySet("rand") || ArraySet("pattern") ||
            root.TryGetProperty("chartModifiers", out var mods) && mods.ValueKind == JsonValueKind.Object &&
            new[] { "longnoteMode", "mineMode", "extranoteType" }.Any(key =>
                mods.TryGetProperty(key, out var mode) && mode.GetInt32() != 0))
            throw new InvalidDataException("issue.beatoraja.random");
        var lanes = new BeatorajaLanes(root, left, right);
        var keys = new List<PlayInput>();
        void Add(long time, int key, bool down)
        {
            token.ThrowIfCancellationRequested();
            if (time is < 0 or > 86_460_000_000 || key is < 0 or >= 18 || keys.Count >= MaxEvents ||
                keys.Count > 0 && time / 1000d < keys[^1].TimeMs)
                throw new InvalidDataException("issue.beatoraja.order");
            keys.Add(new(time / 1000d, key, down));
        }

        if (root.TryGetProperty("keyinput", out var packed) && packed.GetString() is { Length: > 0 } encoded)
        {
            encoded = encoded.Replace('-', '+').Replace('_', '/');
            using var compressed = new MemoryStream(Convert.FromBase64String(encoded.PadRight((encoded.Length + 3) / 4 * 4, '=')));
            using var input = new GZipStream(compressed, CompressionMode.Decompress);
            using var reader = new BinaryReader(input);
            while (input.ReadByte() is int b && b >= 0)
            {
                int signed = unchecked((sbyte)b);
                Add(reader.ReadInt64(), Math.Abs(signed) - 1, signed > 0);
            }
        }
        else if (ArraySet("keylog"))
        {
            // libGDX can omit fields equal to their default values.
            foreach (var log in root.GetProperty("keylog").EnumerateArray())
            {
                long micros = log.TryGetProperty("presstime", out var p) ? p.GetInt64() : 0;
                if (micros == 0 && log.TryGetProperty("time", out var t)) micros = checked(t.GetInt64() * 1000);
                Add(micros, log.TryGetProperty("keycode", out var k) ? k.GetInt32() : 0,
                    log.TryGetProperty("pressed", out var d) && d.GetBoolean());
            }
        }
        if (keys.Count == 0) throw new InvalidDataException("issue.beatoraja.empty");
        var header = new ReplayHeader(ReplaySource.Beatoraja, hash, ChartFormat.Bms, lanes.SourceKeys,
            keys.Max(e => e.Lane) + 1, player, "BMS", string.Join(" ", lanes.Mods.DisplayLabels), keys.Count, played);
        return new(header, chart => Bind(header, keys, chart, lanes, token));
    }

    private static PlayReplay Bind(ReplayHeader header, List<PlayInput> keys, ChartMetadata chart,
        BeatorajaLanes lanes, CancellationToken token)
    {
        var layout = chart.Bms();
        var events = new List<PlayInput>(keys.Count);
        int sideWidth = layout.Width + (layout.Keys == 9 ? 0 : 2);
        Span<int> held = stackalloc int[2];
        held.Clear();
        foreach (var input in keys)
        {
            token.ThrowIfCancellationRequested();
            int side = input.Lane / sideWidth, column = input.Lane % sideWidth;
            if (side >= layout.Sides) throw new InvalidDataException("issue.beatoraja.keys");
            int lane = layout.FirstKey + side * layout.Width + column;
            if (column >= layout.Width)
            {
                if (!layout.Manual) continue;
                lane = side == 0 ? 0 : layout.Lanes - 1;
                // Both directions drive one turntable. Lifting the previous direction
                // must not extinguish the one that is still down.
                int bit = 1 << (column - layout.Width);
                int old = held[side];
                held[side] = input.Down ? old | bit : old & ~bit;
                if (old == held[side] || !input.Down && held[side] != 0) continue;
                if (input.Down && old != 0) events.Add(new(input.TimeMs, lane, false));
            }
            events.Add(input with { Lane = lane });
            if (events.Count > MaxEvents) throw new InvalidDataException("issue.beatoraja.events");
        }
        var reference = new JudgementSource(null, chart.BmsRank, layout.Keys);
        return new(ChartFormat.Bms, header.ChartKey, header.Player, layout.Lanes,
            JudgementConversion.Match(reference.BmsStyle, reference),
            lanes.Mods, CollectionsMarshal.AsSpan(events), laneMap: lanes.Bind(layout))
            { PlayedAt = header.PlayedAt };
    }
}
