using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library.Replays;

// Etterna InputData v3. The filename is the score key followed by the gzip marker.
internal static class EtternaExport
{
    public static string NewFileName() => "S" + RandomNumberGenerator.GetHexString(40) + "z";

    private static string ModText(PlayReplay replay)
    {
        var names = new List<string>();
        foreach (var mod in replay.Mods.Mods)
            switch (mod)
            {
                case ManiaModId.Mirror: names.Add("Mirror"); break;
                case ManiaModId.DoubleTime or ManiaModId.HalfTime or ManiaModId.Nightcore or ManiaModId.Daycore: break;
                default: throw new InvalidDataException("issue.export.mods");
            }
        if (!replay.Profile.MinesEnabled) names.Add("NoMines");
        return names.Count == 0 ? "nomods" : string.Join(',', names);
    }

    public static void Write(Stream output, string fileName, string key, PlayChart chart,
        PlayReplay replay, JudgementProfile rules, double origin)
    {
        string mods = ModText(replay);
        double rate = replay.Mods.PlaybackRate;
        using var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true);
        using var writer = new StreamWriter(gzip, new UTF8Encoding(false)) { NewLine = "\n" };
        int size = 0;
        void Line(FormattableString line)
        {
            var text = line.ToString(CultureInfo.InvariantCulture);
            size += text.Length + 1; // ASCII fields and LF, before compression.
            if (size > ReplayReader.MaxBytes) throw new InvalidDataException("issue.replay.oversized");
            writer.WriteLine(text);
        }

        // The simfile's #OFFSET has the opposite sign to the chart's beat-zero position.
        Line($"{key} {fileName[..^1]} {rate:R} {-chart.ReplayOffsetMs / 1000:R} 0 {mods} 0 3");
        var markers = new EtternaMarkers(chart);
        var judge = new Judgement(chart, replay.Mods, rules)
        {
            ContinueAfterFailure = true,
            HoldDropped = markers.Drop,
            MineTriggered = markers.Mine
        };
        foreach (ref readonly var input in replay.Inputs)
        {
            double at = input.TimeMs + origin;
            if (at - chart.ReplayOffsetMs is < -60000 or > 86460000)
                throw new InvalidDataException("issue.export.incomplete");
            int press = input.Down ? 1 : 0;
            if (judge.Apply(input with { TimeMs = at }) is not { } note)
            {
                Line($"{input.Lane} {press} {at / 1000:0.#########} -1 0 0 0");
                continue;
            }
            int row = markers.Hit(note);
            double offset = (at - note.SourceStartMs) / (1000 * rate);
            Line($"{input.Lane} {press} {at / 1000:0.#########} {row} {offset:0.#########} {EtternaMarkers.Type(note)} {EtternaMarkers.Subtype(note)}");
        }
        // A held key can trigger a later mine, or a released hold can expire after the last edge.
        judge.Advance(Math.Max(judge.TimeMs, chart.EndMs + judge.Rules.MaxTimeout + 1));
        markers.Write(Line);
    }
}
