using YokkoNeko.Core.Play;
using static YokkoNeko.Import.QuaverDocument;

namespace YokkoNeko.Import;

// Quaver.API Qua.GetCommonBpm / NormalizeSVs apply to the root group only.
// Named groups always contain independent, already normalised velocities.
internal static class QuaverTiming
{
    public static double CommonBpm(IReadOnlyList<Tempo> beats, int? end)
    {
        if (end == null) return beats[0].Bpm;
        // Whole milliseconds, including the lead before the first beat. The most
        // recent BPM wins a tie. Ignore points after the last release.
        var totals = new Dictionary<double, int>();
        double until = end.Value;
        for (int i = beats.Count - 1; i >= 0; i--)
        {
            var b = beats[i];
            if (b.At > until) continue;
            double span = until - (i == 0 ? 0 : b.At);
            // Match Quaver.API's signed 32-bit durations even on runtimes whose
            // NaN-to-int conversion differs. NaN lines never enter ChartTiming.
            int duration = double.IsNaN(span) ? int.MinValue : (int)span;
            totals[b.Bpm] = unchecked(totals.GetValueOrDefault(b.Bpm) + duration);
            until = b.At;
        }
        return totals.Count == 0 ? beats[0].Bpm : totals.MaxBy(p => p.Value).Key;
    }

    public static ChartTiming Build(QuaverDocument doc, Tempo[] beats, Dictionary<string, int> ids,
        int end, double common, CancellationToken token)
    {
        string? Field(string key) => doc.Fields.GetValueOrDefault(key);
        if (True(Field("BPMDoesNotAffectScrollVelocity")))
            doc.Default.Initial = Field("InitialScrollVelocity") is { } value ? (float)ChartReader.Number(value) : 0;
        else Normalize(doc.Default, beats, (float)common);

        var global = doc.Groups.GetValueOrDefault("$Global");
        int budget = 1_000_000;
        ScrollTrack Track(Group group)
        {
            token.ThrowIfCancellationRequested();
            var overlay = group == global ? null : global;
            budget -= group.Velocities.Count + group.Factors.Count +
                      (overlay?.Velocities.Count ?? 0) + (overlay?.Factors.Count ?? 0);
            if (budget < 0) throw new InvalidDataException("Quaver 流速组事件过多");
            // Global events follow local ones at the same time. The global initial
            // velocity applies only to notes explicitly assigned to $Global.
            return ScrollTrack.FromKeyframes(group.Initial, group.Velocities.Concat(overlay?.Velocities ?? []),
                group.Factors.Concat(overlay?.Factors ?? []));
        }

        var tracks = new ScrollTrack[ids.Count + 1];
        tracks[0] = Track(doc.Default);
        foreach (var (name, index) in ids) tracks[index] = Track(doc.Groups[name]);
        var timing = new TimingChange[beats.Length];
        var bars = new List<double>();
        for (int i = 0; i < beats.Length; i++)
        {
            var b = beats[i];
            double bpm = Math.Abs(b.Bpm);
            timing[i] = new(b.At, bpm == 0 ? 60000 : Math.Max(1, 60000 / bpm))
                { Meter = b.Meter, Hidden = b.Hidden, Paused = bpm == 0 };
            if (b.Hidden) continue;
            // Quaver advances timing lines in float milliseconds, with a 1 ms
            // gap before a new timing point. Keep its rounding over long sections.
            float limit = i + 1 < beats.Length ? Math.Min(end, (float)beats[i + 1].At - 1) : end;
            float step = b.Meter * (60000f / Math.Min((float)bpm, 9999f));
            for (float bar = (float)b.At; bar < limit; bar += step)
            {
                if ((bars.Count & 1023) == 0) token.ThrowIfCancellationRequested();
                if (bars.Count == 250_000) throw new InvalidDataException("Quaver 小节线过多");
                bars.Add(bar);
            }
        }
        return new ChartTiming(timing, tracks, bars.ToArray()) { LegacyLongNotes = True(Field("LegacyLNRendering")) };
    }

    private static void Normalize(Group group, Tempo[] beats, float common)
    {
        var raw = group.Velocities.OrderBy(v => v.At).ToArray();
        group.Velocities.Clear();
        int cursor = 0;
        float bpm = (float)beats[0].Bpm;
        float? previous = null;
        void Emit(double at, double multiplier)
        {
            float velocity = float.IsInfinity(bpm) ? 128 : (float)multiplier * (bpm / common);
            if (float.IsNaN(velocity)) velocity = 0;
            if (float.IsInfinity(velocity)) velocity = MathF.CopySign(128, velocity);
            // The first effective velocity also governs the approach before the
            // first timing point. A redundant event would introduce extra rounding.
            if (!previous.HasValue) group.Initial = velocity;
            else if (velocity != previous) group.Velocities.Add(new(at, velocity));
            previous = velocity;
        }

        for (int i = 0; i < beats.Length; i++)
        {
            var beat = beats[i];
            while (cursor < raw.Length && raw[cursor].At < beat.At)
            {
                var sv = raw[cursor++];
                Emit(sv.At, sv.Velocity);
            }
            // A BPM change resets SV. Only the last beat at the same instant
            // consumes the simultaneous SV override.
            bpm = (float)beat.Bpm;
            double multiplier = 1;
            if (i + 1 == beats.Length || beats[i + 1].At != beat.At)
                while (cursor < raw.Length && raw[cursor].At == beat.At)
                    multiplier = raw[cursor++].Velocity;
            Emit(beat.At, multiplier);
        }
        for (; cursor < raw.Length; cursor++) Emit(raw[cursor].At, raw[cursor].Velocity);
    }
}
