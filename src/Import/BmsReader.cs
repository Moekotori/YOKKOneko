using System.Globalization;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

internal static class BmsReader
{
    private readonly record struct Object(int Channel, int Id, double Start, double End, bool Mine = false,
        int Tail = -1);

    public static ChartMetadata Read(ReadOnlySpan<char> text, string extension, ChartBody? body, CancellationToken token)
    {
        bool seven = extension.Equals(".bme", StringComparison.OrdinalIgnoreCase);
        bool pms = extension.Equals(".pms", StringComparison.OrdinalIgnoreCase);
        var doc = new BmsDocument(text, token, pms, body?.ReadBga == true);
        var buttons = new PmsChannels();
        var headers = doc.Headers;
        double initial = ChartReader.Number(headers.GetValueOrDefault("BPM", "130"));
        if (initial <= 0) throw new InvalidDataException("issue.bms.bpm");
        var starts = new double[1001];
        var timing = new BeatEvents();
        List<(double Beat, double Scale)>? speeds = null;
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
        bool scratch = false, five = false, dual = headers.GetValueOrDefault("PLAYER") is "2" or "3" or "4";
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
                case BmsDocument.MillisecondStop:
                    timing.At(beat).StopMs += e.Id;
                    continue;
                case BmsDocument.Scroll:
                    if (doc.Lookup("SCROLL", e.Id) is { } speed) timing.At(beat).Scroll = ChartReader.Number(speed);
                    continue;
                case BmsDocument.Speed:
                    if (body != null && doc.Lookup("SPEED", e.Id) is { } scaleText)
                        (speeds ??= []).Add((beat, ChartReader.Number(scaleText)));
                    continue;
                case var channel when BmsBga.IsChannel(channel): continue;
            }

            bool invisible = e.Channel is >= 30 and < 50;
            int lane = e.Channel switch
            {
                >= 100 => e.Channel - 90, >= 50 => e.Channel - 40, >= 30 => e.Channel - 20, _ => e.Channel
            };
            if (pms) buttons.Observe(lane);
            else
            {
                dual |= lane >= 20;
                seven |= lane % 10 is 8 or 9;
                five |= lane % 10 == 5;
                scratch |= lane % 10 == 6;
            }
            if (invisible)
            {
                hasAudio |= doc.Lookup("WAV", e.Id) != null;
                continue;
            }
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
        int keys = pms ? 9 : dual ? width * 2 : width;
        int scratches = 0, scratchHolds = 0;
        foreach (var note in notes)
            if (scratch && note.Channel % 10 == 6)
            {
                scratches++;
                if (note.End > note.Start) scratchHolds++;
            }
        var layout = BmsLayout.Resolve(keys, scratch, body?.AutoScratch == true, notes.Count, scratches);
        int Lane(int channel) => pms ? PmsChannels.Lane(channel) : layout.Lane(channel);
        var summary = new NoteSummary(body, layout.Lanes);
        string? mineSound = doc.Lookup("WAV", doc.Pack("00"));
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
            lastBeat = Math.Max(lastBeat, note.End);
            if (column == 6 && layout.Automatic)
            {
                body?.Cue(start, sound, 100);
                continue;
            }
            int layer = body?.Layer(sound, 100) ?? 0;
            if (note.Mine && mineSound != null)
            {
                hasAudio = true;
                if (body is { MineLayer: 0 }) body.MineLayer = body.Layer(mineSound, 100);
            }
            summary.Add(Lane(note.Channel), start, timeline.Time(note.End), NoteSummary.Color(note.Start),
                new HitSample { Layer = layer }, note.Mine ? NoteKind.Mine : NoteKind.Normal,
                mineDamage: note.Mine ? doc.MineDamage(note.Id) : (byte)0);
        }
        if (summary.Count == 0) throw new InvalidDataException("issue.bms.empty");
        int rank = int.TryParse(headers.GetValueOrDefault("RANK"), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int value) && value is >= 0 and <= 4 ? value : -1;
        double? percent = ChartReader.BmsPositive(headers.GetValueOrDefault("DEFEXRANK"));
        var difficulty = new BmsDifficulty(percent ?? (rank >= 0 ? rank : null),
            ChartReader.BmsPositive(headers.GetValueOrDefault("TOTAL")), RankIsPercent: percent.HasValue);
        if (body != null)
        {
            body.HoldMode = headers.GetValueOrDefault("LNMODE") switch
            {
                "2" => BmsHoldMode.Charge, "3" => BmsHoldMode.HellCharge, _ => BmsHoldMode.Normal
            };
            body.Timing = timeline.Timing(0, lastBeat,
                speeds?.Select(s => new ScrollFactor(timeline.Time(s.Beat), s.Scale)),
                referenceBpm: ChartReader.BmsPositive(headers.GetValueOrDefault("BASEBPM")));
            var images = body.ReadBga ? new BmsBga(doc, body.BgaAsset, layout, pms) : null;
            foreach (var e in doc.Events)
            {
                token.ThrowIfCancellationRequested();
                if (e.Channel == 1)
                    body.Cue(timeline.Time(Beat(e.Measure, e.Fraction)), doc.Lookup("WAV", e.Id), 100);
                if (e.Channel is >= 30 and < 50 && !(e.Channel % 10 == 6 && layout.Automatic))
                    body.KeyChanges.Add(new(Lane(e.Channel - 20), timeline.Time(Beat(e.Measure, e.Fraction)),
                        body.Layer(doc.Lookup("WAV", e.Id), 100)));
                if (BmsBga.IsChannel(e.Channel))
                    images?.Add(e.Channel, timeline.Time(Beat(e.Measure, e.Fraction)), e.Id);
            }
            body.Storyboard = images?.Build();
        }
        string? level = headers.GetValueOrDefault("PLAYLEVEL");
        return new ChartMetadata(ChartFormat.Bms,
            headers.GetValueOrDefault("TITLE", "Untitled"), headers.GetValueOrDefault("ARTIST", "Unknown"),
            headers.GetValueOrDefault("MAKER") ?? headers.GetValueOrDefault("SUBARTIST", "Unknown"),
            headers.GetValueOrDefault("SUBTITLE") ?? (level == null ? $"{keys}K" : $"Level {level}"),
            keys, notes.Count, summary.Holds + (layout.Automatic ? scratchHolds : 0), initial,
            Math.Round(timeline.Time(lastBeat), MidpointRounding.AwayFromZero), backing == 1 ? audio : null,
            headers.GetValueOrDefault("BACKBMP") ?? headers.GetValueOrDefault("STAGEFILE") ?? headers.GetValueOrDefault("BANNER"),
            PreviewName: headers.GetValueOrDefault("PREVIEW"), HasScratch: scratch, PlayLevel: level)
        {
            HasBmsSamples = hasAudio,
            ScratchCount = scratches, ScratchHolds = scratchHolds,
            BmsRank = difficulty.NearestRank ?? rank,
            BmsDifficulty = difficulty
        };
    }

    private static int Hex(int id)
    {
        Span<char> digits = [(char)(id >> 8), (char)(id & 255)];
        return int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value) ? value : 0;
    }
}
