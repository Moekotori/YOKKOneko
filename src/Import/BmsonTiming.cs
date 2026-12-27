using System.Text.Json;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.BmsonData;

namespace YokkoNeko.Import;

internal sealed class BmsonTiming
{
    private readonly BeatTimeline timeline;
    private readonly double resolution;
    private readonly JsonElement lines;

    public BmsonTiming(JsonElement root, JsonElement info, CancellationToken token)
    {
        resolution = Value(info, "resolution", 240);
        if (resolution is <= 0 or > 10_000_000) throw new InvalidDataException("issue.bmson.resolution");
        lines = Field(root, "lines");
        var timing = new BeatEvents();
        timing.At(0).Bpm = Value(info, "init_bpm", 130, "initBPM");
        foreach (var item in Items(root, "bpm_events", "bpmNotes"))
        {
            token.ThrowIfCancellationRequested();
            timing.At(Beat(Pulse(item))).Bpm = Value(item, "bpm", 0, "v");
        }
        foreach (var item in Items(root, "scroll_events"))
            timing.At(Beat(Pulse(item))).Scroll = Value(item, "rate", 1);
        // STOP durations are in pulses at the new tempo, including same-row BPM changes.
        var tempos = timing.Build(token);
        bool stops = false;
        foreach (var item in Items(root, "stop_events", "stopNotes"))
        {
            token.ThrowIfCancellationRequested();
            double beat = Beat(Pulse(item));
            double length = Value(item, "duration", 0, "v");
            if (length < 0) throw new InvalidDataException("issue.bmson.stop");
            timing.At(beat).StopMs += 60000 * length / resolution / tempos.BpmAt(beat);
            stops = true;
        }
        timeline = stops ? timing.Build(token) : tempos;
    }

    public double InitialBpm => timeline.InitialBpm;
    public double Beat(long pulse) => pulse / resolution;
    public double Time(long pulse)
    {
        double ms = timeline.Time(Beat(pulse));
        return ms is >= 0 and <= 86_400_000 ? ms : throw new InvalidDataException("issue.bmson.time");
    }

    public ChartTiming Build(long end)
    {
        double[]? bars = null;
        if (lines.ValueKind == JsonValueKind.Array)
        {
            if (lines.GetArrayLength() > 250_000) throw new InvalidDataException("issue.bmson.barlines");
            bars = lines.EnumerateArray().Select(x => Time(Pulse(x))).Distinct().Order().ToArray();
        }
        return timeline.Timing(0, Beat(end), explicitBars: bars);
    }
}
