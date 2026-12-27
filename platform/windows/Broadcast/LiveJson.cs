using System.Buffers;
using System.Text.Json;
using YokkoNeko.Runtime.Broadcast;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Broadcast;

[Flags]
internal enum Fields { Song = 1, Play = 2, Keys = 4, Timing = 8, Training = 16, Curve = 32, All = 63 }

// A socket owns one reusable buffer. The next sample is encoded only after
// its previous send has finished. No per-client queue of historical frames.
internal sealed class LiveJson : IDisposable
{
    private readonly ArrayBufferWriter<byte> buffer = new(4096);
    private readonly Utf8JsonWriter json;
    public LiveJson() => json = new(buffer);

    public ReadOnlyMemory<byte> Encode(in LiveSnapshot s, Fields fields)
    {
        buffer.Clear();
        json.Reset(buffer);
        json.WriteStartObject();
        json.WriteNumber("version", 1);
        json.WriteNumber("sequence", s.Sequence);
        json.WriteNumber("generation", s.Generation);
        json.WriteString("state", s.State ?? "idle");
        if (s.Song is { } song)
        {
            if ((fields & Fields.Song) != 0)
            {
                json.WriteStartObject("song");
                json.WriteString("title", song.Title);
                json.WriteString("artist", song.Artist);
                json.WriteString("difficulty", song.Difficulty);
                json.WriteString("mods", song.Mods);
                json.WriteString("rules", song.Rules);
                json.WriteNumber("keys", s.Keys);
                json.WriteEndObject();
            }
            if ((fields & Fields.Play) != 0) Play(s);
            if ((fields & Fields.Keys) != 0) Keys(s);
            if ((fields & Fields.Timing) != 0) Timing(s);
            if ((fields & Fields.Training) != 0) Training(s);
            if ((fields & Fields.Curve) != 0 && s.Curve != null) Curve(s.Curve);
        }
        json.WriteEndObject();
        json.Flush();
        return buffer.WrittenMemory;
    }

    private void Number(string name, double? value)
    {
        if (value is double v && double.IsFinite(v)) json.WriteNumber(name, Math.Round(v, 4));
        else json.WriteNull(name);
    }

    private void Play(in LiveSnapshot s)
    {
        var r = s.Result;
        json.WriteStartObject("play");
        json.WriteString("mode", s.Replay ? "replay" : s.Recorded ? "auto" : "manual");
        json.WriteNumber("startMs", s.StartMs);
        json.WriteNumber("endMs", s.EndMs);
        Number("chartMs", s.ChartMs);
        Number("rate", s.Rate);
        json.WriteNumber("danStage", s.Stage);
        json.WriteBoolean("failed", s.Failed);
        Number("health", s.ShowHealth ? s.Health : null);
        json.WriteNumber("score", s.Score);
        json.WriteNumber("combo", r.Combo);
        json.WriteNumber("maxCombo", r.MaxCombo);
        Number("accuracy", r.Accuracy * 100);
        Number("ceiling", s.Ceiling * 100);
        json.WriteStartObject("hits");
        json.WriteNumber("perfect", r.Perfect);
        json.WriteNumber("great", r.Great);
        json.WriteNumber("good", r.Good);
        json.WriteNumber("ok", r.Ok);
        json.WriteNumber("meh", r.Meh);
        json.WriteNumber("miss", r.Miss);
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private void Keys(in LiveSnapshot s)
    {
        json.WriteStartObject("keys");
        Number("timeMs", s.TimeMs);
        json.WriteNumber("downMask", s.Down);
        json.WriteNumber("kps", s.Left + s.Middle + s.Right);
        json.WriteNumber("peak", s.Peak);
        json.WriteNumber("left", s.Left);
        json.WriteNumber("center", s.Middle);
        json.WriteNumber("right", s.Right);
        json.WriteStartArray("lanes");
        for (int i = 0; i < s.Keys; i++)
        {
            var load = s.Lanes[i].Load;
            json.WriteStartObject();
            json.WriteNumber("kps", load.Kps);
            json.WriteNumber("peak", load.Peak);
            json.WriteNumber("presses", load.Count);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteNumber("edgeCount", s.EdgeTotal);
        json.WriteStartArray("edges");
        for (int i = 0; i < s.EdgeCount; i++)
        {
            var edge = s.Edges[i];
            json.WriteStartObject();
            json.WriteNumber("id", s.EdgeTotal - s.EdgeCount + i + 1);
            Number("timeMs", edge.TimeMs);
            json.WriteNumber("lane", edge.Lane);
            json.WriteBoolean("down", edge.Down);
            json.WriteBoolean("counted", edge.Counted);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private void Timing(in LiveSnapshot s)
    {
        json.WriteStartObject("timing");
        Number("ur", s.Ur);
        Number("recentUr", s.SampleCount < 2 ? null : s.RecentUr);
        Number("meanMs", s.MeanMs);
        Number("tailMs", s.TailMs);
        json.WriteNumber("early", s.Early);
        json.WriteNumber("late", s.Late);
        json.WriteNumber("samples", s.SampleCount);
        json.WriteStartArray("laneMeanMs");
        for (int i = 0; i < s.Keys; i++)
            if (s.Lanes[i].MeanMs is double value) json.WriteNumberValue(Math.Round(value, 3));
            else json.WriteNullValue();
        json.WriteEndArray();
        json.WriteNumber("hitCount", s.HitTotal);
        json.WriteStartArray("hits");
        for (int i = 0; i < s.HitCount; i++)
        {
            var hit = s.Hits[i];
            json.WriteStartObject();
            json.WriteNumber("id", s.HitTotal - s.HitCount + i + 1);
            json.WriteNumber("lane", hit.Lane);
            Number("chartMs", hit.TimeMs);
            Number("errorMs", hit.PlaybackErrorMs);
            json.WriteString("edge", hit.Edge.ToString());
            json.WriteString("grade", hit.Grade.ToString());
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private void Training(in LiveSnapshot s)
    {
        json.WriteStartObject("training");
        json.WriteString("source", s.Target.Source.ToString());
        Number("target", s.Target.Active ? s.Target.Accuracy * 100 : null);
        Number("margin", s.Target.Active && !s.Target.Invalid ? s.Margin * 100 : null);
        json.WriteBoolean("invalid", s.Target.Invalid);
        if (!s.Recorded)
        {
            json.WriteNumber("attempts", s.Practice.Attempts);
            json.WriteNumber("retries", s.Practice.Retries);
            Number("playedMs", s.Practice.PlayedMs);
            Number("furthest", s.Practice.Furthest * 100);
            Number("bestAccuracy", s.Practice.BestAccuracy * 100);
            json.WriteNumber("bestCombo", s.Practice.BestCombo);
            json.WriteStartArray("trend");
            for (int i = 0; i < s.TrendCount; i++) json.WriteNumberValue(Math.Round(s.Trend[i] * 100, 4));
            json.WriteEndArray();
        }
        json.WriteEndObject();
    }

    private void Curve(TrainingCurve curve)
    {
        json.WriteStartObject("curve");
        json.WriteNumber("endMs", curve.EndMs);
        json.WriteString("metric", curve.HasPressure ? "pressure" : "density");
        json.WriteStartArray("values");
        foreach (byte bin in curve.Values(CurveMode.Pressure).Span) json.WriteNumberValue(bin);
        json.WriteEndArray();
        json.WriteEndObject();
    }

    public void Dispose() => json.Dispose();
}
