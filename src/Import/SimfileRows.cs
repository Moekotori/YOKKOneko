using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using System.Security.Cryptography;

namespace YokkoNeko.Import;

internal static class SimfileRows
{
    private readonly record struct Cell(char Kind, int Sample);
    private readonly record struct Hold(double Beat, NoteKind Kind, HitSample Sound);

    public static int Width(string data)
    {
        Span<Cell> row = stackalloc Cell[ChartMetadata.MaxManiaKeys];
        foreach (var line in data.AsSpan().EnumerateLines())
        {
            var trimmed = line.TrimStart(", \t".AsSpan()).Trim();
            if (!trimmed.IsEmpty) return ReadRow(trimmed, row);
        }
        return 0;
    }

    public static NoteSummary Parse(string data, int keys, SimfileTiming timing, ChartBody? body,
        string? sampleNames, CancellationToken token)
    {
        var summary = new NoteSummary(body, keys);
        var samples = body == null ? [] : sampleNames?.Split(',', StringSplitOptions.TrimEntries) ?? [];
        // Routine charts store each player's measures separately on the same lanes.
        // Keep their hold state independent and project both onto the same song clock.
        int split = data.IndexOf('&');
        using var key = body == null && split < 0 ? IncrementalHash.CreateHash(HashAlgorithmName.SHA1) : null;
        double lastBeat = ReadPart(split < 0 ? data : data.AsSpan(0, split), keys, timing, body,
            summary, samples, key, token);
        if (split >= 0)
        {
            var other = data.AsSpan(split + 1);
            if (other.Contains('&')) throw new InvalidDataException("issue.sim.rows");
            lastBeat = Math.Max(lastBeat, ReadPart(other, keys, timing, body, summary, samples, null, token));
        }
        if (key != null) summary.ReplayKey = "X" + Convert.ToHexString(key.GetHashAndReset());
        if (body != null)
        {
            body.ReplayOffsetMs = timing.Offset;
            body.Timing = timing.Grid.Timing(timing.Offset, lastBeat, timing.Factors);
        }
        return summary;
    }

    private static double ReadPart(ReadOnlySpan<char> remaining, int keys, SimfileTiming timing,
        ChartBody? body, NoteSummary summary, string[] samples, IncrementalHash? key, CancellationToken token)
    {
        var grid = timing.Grid;
        Span<byte> keyRow = stackalloc byte[ChartMetadata.MaxManiaKeys + 10];
        Span<Hold?> holds = stackalloc Hold?[keys];
        holds.Clear();
        Span<Cell> row = stackalloc Cell[ChartMetadata.MaxManiaKeys];
        int measure = 0;
        double lastBeat = 0;
        while (!remaining.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            int split = MeasureEnd(remaining);
            var section = split < 0 ? remaining : remaining[..split];
            remaining = split < 0 ? default : remaining[(split + 1)..];
            int count = 0;
            foreach (var line in section.EnumerateLines())
                if (!line.IsWhiteSpace()) count++;
            int index = 0;
            foreach (var line in section.EnumerateLines())
            {
                if (line.IsWhiteSpace()) continue;
                token.ThrowIfCancellationRequested();
                if (ReadRow(line.Trim(), row) != keys)
                    throw new InvalidDataException("issue.sim.lanes");
                double beat = measure * 4d + Math.Round(index++ * 192d / count) / 48;
                bool judged = grid.Judged(beat);
                if (key != null && judged)
                {
                    // Etterna Steps::GenerateChartKey uses note types and BPM on nonempty
                    // rows. Hold tails live on the head and are empty in NoteData.
                    for (int i = 0; i < keys; i++)
                        keyRow[i] = (byte)(row[i].Kind switch
                        {
                            '1' => '1', '2' or '4' => '2', 'M' => '4', 'L' => '5',
                            'K' => '6', 'F' => '7', _ => '0'
                        });
                    if (keyRow[..keys].ContainsAnyExcept((byte)'0'))
                    {
                        int bpm = (int)((float)grid.BpmAt(beat) + 0.374643f);
                        bpm.TryFormat(keyRow[keys..], out int digits, provider: System.Globalization.CultureInfo.InvariantCulture);
                        key.AppendData(keyRow[..(keys + digits)]);
                    }
                }
                double at = grid.Time(beat) + timing.Offset;
                lastBeat = beat;
                for (int lane = 0; lane < keys; lane++)
                {
                    var (code, sample) = row[lane];
                    if (code == '3')
                    {
                        if (holds[lane] is { } head)
                        {
                            holds[lane] = null;
                            summary.Add(lane, grid.Time(head.Beat) + timing.Offset, at, NoteSummary.Color(head.Beat),
                                head.Sound, head.Kind);
                        }
                        continue;
                    }
                    if (!judged || code is '0' or 'F') continue;
                    string? file = (uint)sample < samples.Length ? samples[sample] : null;
                    if (code == 'K') { body?.Cue(at, file, 100); continue; }
                    var sound = new HitSample { Layer = body?.Layer(file, 100) ?? 0 };
                    if (code is '2' or '4')
                    {
                        holds[lane] = new(beat, code == '4' ? NoteKind.Roll : NoteKind.Normal, sound);
                        continue;
                    }
                    if (code is '1' or 'M' or 'L')
                        summary.Add(lane, at, at, NoteSummary.Color(beat), sound,
                            code switch { 'M' => NoteKind.Mine, 'L' => NoteKind.Lift, _ => NoteKind.Normal });
                }
            }
            if (++measure > 250_000) throw new InvalidDataException("issue.sim.measures");
        }
        return lastBeat;
    }

    // A modifier list attached to one cell may itself contain commas.
    private static int MeasureEnd(ReadOnlySpan<char> text)
    {
        int start = 0;
        while (start < text.Length)
        {
            int offset = text[start..].IndexOfAny(',', '{', '<');
            if (offset < 0) break;
            start += offset;
            if (text[start] == ',') return start;
            int end = text[start..].IndexOf(text[start] == '{' ? '}' : '>');
            if (end < 0) throw new InvalidDataException("issue.sim.note");
            start += end + 1;
        }
        return -1;
    }

    // Attached keysounds and attack annotations are part of one column.
    private static int ReadRow(ReadOnlySpan<char> line, Span<Cell> row)
    {
        int count = 0;
        for (int i = 0; i < line.Length && line[i] is not (',' or '&'); i++)
        {
            if (char.IsWhiteSpace(line[i])) continue;
            if (count == row.Length) return count + 1;
            char code = char.ToUpperInvariant(line[i]);
            int sample = -1;
            while (i + 1 < line.Length && line[i + 1] is '[' or '{' or '<')
            {
                char close = line[++i] switch { '[' => ']', '{' => '}', _ => '>' };
                int length = line[(i + 1)..].IndexOf(close);
                if (length < 0) throw new InvalidDataException("issue.sim.note");
                if (close == ']' && !int.TryParse(line.Slice(i + 1, length), out sample)) sample = -1;
                i += length + 1;
            }
            row[count++] = new(code, sample);
        }
        return count;
    }
}
