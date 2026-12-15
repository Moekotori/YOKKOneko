using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Import;

internal static class BmsReader
{
    public static ChartMetadata Read(ReadOnlySpan<char> text, bool seven, CancellationToken token)
    {
        var document = new BmsDocument(text, token);
        var headers = document.Headers;
        var measures = document.Measures;
        double initial = ChartReader.Number(headers.GetValueOrDefault("BPM", "130"));
        if (initial <= 0) throw new InvalidDataException("Invalid BMS BPM.");
        double bpm = initial, time = 0, end = 0;
        var starts = new double[1001];
        for (int i = 0; i < 1000; i++)
            starts[i + 1] = starts[i] + measures.GetValueOrDefault(i, 4);

        int notes = 0, holds = 0, backingSamples = 0;
        bool scratch = false, five = false, dual = headers.GetValueOrDefault("PLAYER") == "3";
        int lnobj = BmsDocument.Pack(headers.GetValueOrDefault("LNOBJ"));
        string? audio = null;
        Span<bool> canExtend = stackalloc bool[30];
        Span<bool> holding = stackalloc bool[30];
        canExtend.Clear();
        holding.Clear();
        double lastBeat = 0;
        foreach (var e in document.Events)
        {
            token.ThrowIfCancellationRequested();
            double beat = starts[e.Measure] + e.Fraction * measures.GetValueOrDefault(e.Measure, 4);
            time += (beat - lastBeat) * 60000 / bpm;
            lastBeat = beat;
            switch (e.Channel)
            {
                case 1:
                    backingSamples++;
                    if (backingSamples == 1) audio = headers.GetValueOrDefault("WAV" + e.Code);
                    continue;
                case 3:
                    if (int.TryParse(e.Code, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hex) && hex > 0)
                        bpm = hex;
                    continue;
                case 8:
                    if (headers.TryGetValue("BPM" + e.Code, out var tempo) && ChartReader.Number(tempo) is > 0 and var next)
                        bpm = next;
                    continue;
                case 9:
                    if (headers.TryGetValue("STOP" + e.Code, out var stop))
                        time += Math.Max(0, ChartReader.Number(stop)) * 60000 / (48 * bpm);
                    continue;
            }

            int lane = e.Channel >= 50 ? e.Channel - 40 : e.Channel;
            dual |= lane >= 20;
            seven |= lane % 10 is 8 or 9;
            five |= lane % 10 == 5;
            if (lane % 10 == 6)
            {
                scratch = true;
                continue;
            }

            if (e.Channel >= 50)
            {
                holding[lane] = !holding[lane];
                if (holding[lane]) continue;
                notes++;
                holds++;
            }
            else if (e.Id == lnobj)
            {
                if (!canExtend[lane]) continue;
                holds++;
                canExtend[lane] = false;
            }
            else
            {
                notes++;
                canExtend[lane] = true;
            }
            end = time;
        }

        if (notes == 0 || !double.IsFinite(end)) throw new InvalidDataException("Empty or invalid BMS chart.");
        int keys = (seven ? 7 : five || dual ? 5 : 4) * (dual ? 2 : 1);
        string? level = headers.GetValueOrDefault("PLAYLEVEL");
        return new ChartMetadata(ChartFormat.Bms,
            headers.GetValueOrDefault("TITLE", "Untitled"), headers.GetValueOrDefault("ARTIST", "Unknown"),
            headers.GetValueOrDefault("SUBARTIST", "Unknown"),
            headers.GetValueOrDefault("SUBTITLE") ?? (level == null ? $"{keys}K" : $"Level {level}"),
            keys, notes, holds, initial, end, backingSamples == 1 ? audio : null,
            headers.GetValueOrDefault("BACKBMP") ?? headers.GetValueOrDefault("STAGEFILE") ?? headers.GetValueOrDefault("BANNER"),
            PreviewName: headers.GetValueOrDefault("PREVIEW"), HasScratch: scratch, PlayLevel: level);
    }
}
