using System.Globalization;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class BmsReader
{
    private readonly record struct Object(int Channel, int Id, double Start, double End, bool Mine = false,
        int Tail = -1);

    public static ChartMetadata Read(ReadOnlySpan<char> text, bool seven, ChartBody? body, CancellationToken token)
    {
        var doc = new BmsDocument(text, token);
        var headers = doc.Headers;
        double initial = ChartReader.Number(headers.GetValueOrDefault("BPM", "130"));
        if (initial <= 0) throw new InvalidDataException("Invalid BMS BPM.");
        var starts = new double[1001];
        var timing = new BeatEvents();
        timing.At(0).Bpm = initial;
        double previous = 4;
        for (int i = 0; i < 1000; i++)
        {
            double length = doc.Measures.GetValueOrDefault(i, 4);
            if (length != previous) timing.At(starts[i]).BarBeats = length;
            starts[i + 1] = starts[i] + length;
            previous = length;
        }

        int backing = 0;
        bool hasAudio = false;
        bool scratch = false, five = false, dual = headers.GetValueOrDefault("PLAYER") == "3";
        int lnobj = doc.Pack(headers.GetValueOrDefault("LNOBJ"));
        bool filled = headers.GetValueOrDefault("LNTYPE") == "2";
        string? audio = null;
        var notes = new List<Object>();
        var taps = new int[30];
        var longs = new int[30];
        Array.Fill(taps, -1);
        Array.Fill(longs, -1);
        double bpm = initial;
        double Beat(int measure, double fraction) => fraction == 1 ? starts[measure + 1] :
            starts[measure] + fraction * doc.Measures.GetValueOrDefault(measure, 4);
        foreach (var e in doc.Events)
        {
            token.ThrowIfCancellationRequested();
            double beat = Beat(e.Measure, e.Fraction);
            switch (e.Channel)
            {
                case 1:
                    if (++backing == 1) audio = doc.Lookup("WAV", e.Id);
                    hasAudio |= doc.Lookup("WAV", e.Id) != null;
                    continue;
                case 3:
                    int hex = Hex(e.Id);
                    if (hex > 0) timing.At(beat).Bpm = bpm = hex;
                    continue;
                case 8:
                    if ((doc.Lookup("BPM", e.Id) ?? doc.Lookup("EXBPM", e.Id)) is { } tempo &&
                        ChartReader.Number(tempo) is > 0 and var next) timing.At(beat).Bpm = bpm = next;
                    continue;
                case 9:
                    // Channel order resolves both BPM forms before measuring a same-row STOP.
                    if (doc.Lookup("STOP", e.Id) is { } stop)
                        timing.At(beat).StopMs += Math.Max(0, ChartReader.Number(stop)) * 60000 / (48 * bpm);
                    continue;
                case BmsDocument.Scroll:
                    if (doc.Lookup("SCROLL", e.Id) is { } speed) timing.At(beat).Scroll = ChartReader.Number(speed);
                    continue;
                case 4 or 7: continue;
            }

            int lane = e.Channel switch { >= 100 => e.Channel - 90, >= 50 => e.Channel - 40, _ => e.Channel };
            dual |= lane >= 20;
            seven |= lane % 10 is 8 or 9;
            five |= lane % 10 == 5;
            scratch |= lane % 10 == 6;
            if (e.Channel >= 100)
            {
                notes.Add(new(lane, e.Id, beat, beat, true));
                continue;
            }
            if (e.Channel >= 50)
            {
                taps[lane] = -1;
                int head = longs[lane];
                if (filled)
                {
                    double end = Beat(e.Measure, e.Next);
                    if (head >= 0 && notes[head].End >= beat)
                        notes[head] = notes[head] with { End = Math.Max(notes[head].End, end) };
                    else
                    {
                        longs[lane] = notes.Count;
                        notes.Add(new(lane, e.Id, beat, end));
                    }
                }
                else if (head >= 0)
                {
                    notes[head] = notes[head] with { End = beat, Tail = e.Id };
                    longs[lane] = -1;
                }
                else
                {
                    longs[lane] = notes.Count;
                    notes.Add(new(lane, e.Id, beat, beat));
                }
            }
            else if (e.Id == lnobj)
            {
                int head = taps[lane];
                if (head >= 0) notes[head] = notes[head] with { End = beat, Tail = e.Id };
                taps[lane] = -1;
            }
            else
            {
                taps[lane] = notes.Count;
                notes.Add(new(lane, e.Id, beat, beat));
            }
        }

        var timeline = timing.Build(token);
        int width = seven ? 7 : five || dual ? 5 : 4;
        int keys = dual ? width * 2 : width;
        int playKeys = ChartMetadata.PlayableKeys(ChartFormat.Bms, keys);
        var summary = new NoteSummary(body, playKeys);
        double lastBeat = 0;
        foreach (var note in notes)
        {
            token.ThrowIfCancellationRequested();
            int column = note.Channel % 10;
            double start = timeline.Time(note.Start);
            string? sound = note.Mine ? null : doc.Lookup("WAV", note.Id);
            hasAudio |= sound != null;
            // A separate end sound belongs on the timeline. Repeated head IDs are only LN markers.
            if (note.Tail >= 0 && note.Tail != note.Id && doc.Lookup("WAV", note.Tail) is { } release)
            {
                body?.Cue(timeline.Time(note.End), release, 100);
                hasAudio = true;
            }
            if (column == 6)
            {
                body?.Cue(start, sound, 100);
                continue;
            }
            int lane = column <= 5 ? column - 1 : column - 3;
            if (note.Channel >= 20) lane += width;
            if (keys == 5) lane++; // Centre the five keys on the seven-key layout.
            int layer = body?.Layer(sound, 100) ?? 0;
            summary.Add(lane, start, timeline.Time(note.End), NoteSummary.Color(note.Start),
                new HitSample { Layer = layer }, note.Mine ? NoteKind.Mine : NoteKind.Normal);
            lastBeat = Math.Max(lastBeat, note.End);
        }
        if (summary.Count == 0) throw new InvalidDataException("Empty BMS chart.");
        if (body != null)
        {
            body.Timing = timeline.Timing(0, lastBeat);
            var images = body.ReadStoryboard ? new BmsImages() : null;
            foreach (var e in doc.Events)
            {
                token.ThrowIfCancellationRequested();
                if (e.Channel == 1)
                    body.Cue(timeline.Time(Beat(e.Measure, e.Fraction)), doc.Lookup("WAV", e.Id), 100);
                if (e.Channel is 4 or 7)
                    images?.Add(e.Channel, timeline.Time(Beat(e.Measure, e.Fraction)), doc.Lookup("BMP", e.Id));
            }
            body.Storyboard = images?.Build(summary.End!.Value + 3000);
        }
        string? level = headers.GetValueOrDefault("PLAYLEVEL");
        return new ChartMetadata(ChartFormat.Bms,
            headers.GetValueOrDefault("TITLE", "Untitled"), headers.GetValueOrDefault("ARTIST", "Unknown"),
            headers.GetValueOrDefault("MAKER") ?? headers.GetValueOrDefault("SUBARTIST", "Unknown"),
            headers.GetValueOrDefault("SUBTITLE") ?? (level == null ? $"{keys}K" : $"Level {level}"),
            keys, summary.Count, summary.Holds, initial, summary.End, backing == 1 ? audio : null,
            headers.GetValueOrDefault("BACKBMP") ?? headers.GetValueOrDefault("STAGEFILE") ?? headers.GetValueOrDefault("BANNER"),
            PreviewName: headers.GetValueOrDefault("PREVIEW"), HasScratch: scratch, PlayLevel: level)
        {
            HasBmsSamples = hasAudio,
            BmsRank = int.TryParse(headers.GetValueOrDefault("RANK"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int rank) && rank is >= 0 and <= 4 ? rank : -1
        };
    }

    private static int Hex(int id)
    {
        Span<char> digits = [(char)(id >> 8), (char)(id & 255)];
        return int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value) ? value : 0;
    }
}
