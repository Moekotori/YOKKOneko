using YokkoNeko.Core.Play;
using System.Security.Cryptography;

namespace YokkoNeko.Import;

internal static class SimfileRows
{
    private readonly record struct Cell(char Kind, int Sample);
    private readonly record struct Hold(double Beat, NoteKind Kind, HitSample Sound);

    public static int Width(string data)
    {
        Span<Cell> row = stackalloc Cell[7];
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
        var grid = timing.Grid;
        var summary = new NoteSummary(body, keys);
        using var key = body == null ? IncrementalHash.CreateHash(HashAlgorithmName.SHA1) : null;
        Span<byte> keyRow = stackalloc byte[20];
        var samples = body == null ? [] : sampleNames?.Split(',', StringSplitOptions.TrimEntries) ?? [];
        Span<Hold?> holds = stackalloc Hold?[7];
        holds.Clear();
        Span<Cell> row = stackalloc Cell[7];
        var remaining = data.AsSpan();
        int measure = 0;
        double lastBeat = 0;
        while (!remaining.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            int split = remaining.IndexOf(',');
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
                    throw new InvalidDataException("SM / SSC 同一难度的轨道数不一致");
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
            if (++measure > 250_000) throw new InvalidDataException("SM / SSC 小节数量超出支持范围");
        }
        if (key != null) summary.ReplayKey = "X" + Convert.ToHexString(key.GetHashAndReset());
        if (body != null)
        {
            body.ReplayOffsetMs = timing.Offset;
            body.Timing = grid.Timing(timing.Offset, lastBeat, timing.Factors);
        }
        return summary;
    }

    // Attached keysounds and attack annotations are part of one column.
    private static int ReadRow(ReadOnlySpan<char> line, Span<Cell> row)
    {
        int count = 0;
        for (int i = 0; i < line.Length && line[i] != ','; i++)
        {
            if (char.IsWhiteSpace(line[i])) continue;
            if (count == row.Length) return count + 1;
            char code = char.ToUpperInvariant(line[i]);
            int sample = -1;
            while (i + 1 < line.Length && line[i + 1] is '[' or '{' or '<')
            {
                char close = line[++i] switch { '[' => ']', '{' => '}', _ => '>' };
                int length = line[(i + 1)..].IndexOf(close);
                if (length < 0) throw new InvalidDataException("SM / SSC 音符附加信息未结束");
                if (close == ']' && !int.TryParse(line.Slice(i + 1, length), out sample)) sample = -1;
                i += length + 1;
            }
            row[count++] = new(code, sample);
        }
        return count;
    }
}
