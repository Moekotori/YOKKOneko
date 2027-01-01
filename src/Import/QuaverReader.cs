using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.QuaverDocument;

namespace YokkoNeko.Import;

internal static class QuaverReader
{
    public static ChartMetadata? Read(string text, ChartBody? body, CancellationToken token)
    {
        var doc = QuaverDocument.Parse(text, body != null, token);
        string? Field(string key) => doc.Fields.GetValueOrDefault(key);
        int? Id(string key, int min = 1) => int.TryParse(Field(key), out int n) && n >= min ? n : null;
        int keys = Field("Mode")?.ToUpperInvariant() switch
        {
            "KEYS4" or "1" => 4, "KEYS7" or "2" => 7,
            null => throw new InvalidDataException("issue.quaver.mode"), _ => 0
        };
        if (keys == 0 || True(Field("HasScratchKey"))) return null;
        if (Id("QuaVersion") > 1) throw new InvalidDataException("issue.quaver.version");

        var tempos = doc.Tempos.Where(t => double.IsFinite(t.At)).OrderBy(t => t.At).ToArray();
        bool placeholderLines = tempos.Length != doc.Tempos.Count;
        if (tempos.Length == 0) tempos = [new(0, 120, 4, false)];
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int GroupId(string? id)
        {
            if (body == null || id is null or "$Default") return 0;
            if (ids.TryGetValue(id, out int index)) return index;
            // $Global exists even when the writer omits its empty definition.
            // Only build a separate track for a group actually used by notes.
            if (id == "$Global") doc.Groups.TryAdd(id, new());
            else if (!doc.Groups.ContainsKey(id)) return 0;
            return ids[id] = ids.Count + 1;
        }
        string? SamplePath(Sound sound) => sound.Sample > 0 && sound.Sample <= doc.Samples.Count
            ? doc.Samples[sound.Sample - 1] : null;
        var summary = new NoteSummary(body, keys);
        foreach (var note in doc.Hits)
        {
            token.ThrowIfCancellationRequested();
            int layer = 0;
            if (body != null && note.Sounds != null)
                foreach (var sound in note.Sounds)
                    layer = body.Layer(SamplePath(sound), sound.Volume <= 0 ? 100 : sound.Volume, layer);
            if (note.Lane < 1 || note.Lane > keys || note.End != 0 && note.End < note.Start)
                throw new InvalidDataException("issue.quaver.lane");
            double end = note.End == 0 || note.Mine ? note.Start : note.End;
            summary.Add(note.Lane - 1, note.Start, end, body == null ? (byte)0 : Color(tempos, note.Start),
                new HitSample(note.Flags, 0, 0, 0) { Layer = layer }, note.Mine ? NoteKind.Mine : NoteKind.Normal,
                GroupId(note.Group));
        }
        // Preserve the original positions of NaN placeholders only for the
        // published BPM calculation. Timeline lookups always use finite times.
        double common = QuaverTiming.CommonBpm(placeholderLines ? doc.Tempos : tempos, summary.End);
        if (body != null)
        {
            foreach (var (at, sound) in doc.Effects)
                body.Cue(at, SamplePath(sound), sound.Volume <= 0 ? 100 : sound.Volume);
            body.Timing = QuaverTiming.Build(doc, tempos, ids, summary.End ?? 0, common, token);
        }

        return new(ChartFormat.Quaver, Field("Title") ?? "Untitled", Field("Artist") ?? "Unknown",
            Field("Creator") ?? "Unknown", Field("DifficultyName") ?? $"{keys}K", keys, summary.Count, summary.Holds,
            Valid(tempos[0].Bpm), summary.End, Field("AudioFile"), Field("BackgroundFile"), Id("SongPreviewTime", 0),
            TitleUnicode: Field("TitleUnicode"), ArtistUnicode: Field("ArtistUnicode"),
            BeatmapId: Id("MapId"), BeatmapSetId: Id("MapSetId"), CommonBpm: Valid(common), PlayableLengthMs: summary.Length);
    }

    private static double? Valid(double bpm) => double.IsFinite(bpm) && bpm is > 0 and < 1_000_000 ? bpm : null;
    private static double Period(double bpm) => Valid(bpm) is { } n ? 60_000 / n : 500;

    private static byte Color(Tempo[] tempos, double ms)
    {
        int lo = 0, hi = tempos.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (tempos[mid].At <= ms) lo = mid;
            else hi = mid;
        }
        return NoteSummary.Color((ms - tempos[lo].At) / Period(tempos[lo].Bpm));
    }
}
