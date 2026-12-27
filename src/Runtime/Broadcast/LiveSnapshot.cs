using System.Runtime.CompilerServices;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Runtime.Broadcast;

// Only explicitly selected public data. Never keep the chart, judge, mutable
// frame, local paths, bindings or player account in an outgoing snapshot.
public sealed record LiveSong(string Title, string Artist, string Difficulty, string Mods, string Rules);
public readonly record struct LiveLane(LaneLoad Load, double? MeanMs);
[InlineArray(PlayChart.MaxLanes)] public struct LiveLanes { private LiveLane first; }
[InlineArray(32)] public struct RecentEdges { private KeyEdge first; }
[InlineArray(16)] public struct RecentHits { private HitTiming first; }
[InlineArray(5)] public struct RecentPlays { private double first; }

public struct LiveSnapshot
{
    public long Sequence;
    public int Generation;
    public string? State;
    public LiveSong? Song;
    public TrainingCurve? Curve;
    public int Keys, Score, Down, Left, Middle, Right, Peak, Stage, EndMs, StartMs;
    public double ChartMs, Rate, TimeMs, Ceiling, Margin, Ur, Health;
    public bool Recorded, Replay, Failed, ShowHealth;
    public Result Result;
    public TrainingTarget Target;
    public PracticeStats Practice;
    public LiveLanes Lanes;
    public int Early, Late, SampleCount;
    public double RecentUr;
    public double? MeanMs, TailMs;
    public int EdgeCount, EdgeTotal, HitCount, HitTotal, TrendCount;
    public RecentEdges Edges;
    public RecentHits Hits;
    public RecentPlays Trend;

    internal void Capture(PlayFrame frame)
    {
        Curve = frame.Curve;
        Keys = frame.Chart.Keys;
        ChartMs = double.IsFinite(frame.JudgementTimeMs) ? frame.JudgementTimeMs : 0;
        Rate = frame.Rate;
        StartMs = frame.Range?.StartMs ?? 0;
        EndMs = frame.Range?.EndMs ?? frame.Chart.EndMs;
        Recorded = frame.HasRecordedInput;
        Replay = frame.Replay;
        Failed = frame.Failed;
        Stage = frame.DanStage;
        Score = frame.Score;
        Result = frame.Result;
        ShowHealth = frame.ShowHealth;
        Health = frame.Health;
        Ceiling = frame.MaximumAccuracy;
        Margin = frame.Margin;
        Target = frame.Target;
        Practice = frame.Practice;
        TrendCount = frame.Trend.Length;
        for (int i = 0; i < TrendCount; i++) Trend[i] = frame.Trend.Span[i];

        var keys = frame.Keys;
        TimeMs = keys.NowMs;
        Down = keys.DownMask;
        Left = keys.Load.Left;
        Middle = keys.Load.Middle;
        Right = keys.Load.Right;
        Peak = keys.Load.Peak;
        for (int i = 0; i < Keys; i++)
        {
            var lane = frame.Window.Lane(i);
            Lanes[i] = new(keys.Load.Lane(i), lane.Count == 0 ? null : lane.MeanMs);
        }
        EdgeTotal = keys.Total;
        EdgeCount = Math.Min(keys.Count, ((Span<KeyEdge>)Edges).Length);
        for (int i = 0; i < EdgeCount; i++) Edges[i] = keys.Recent(EdgeCount - i - 1);

        var window = frame.Window.All;
        Early = window.Early;
        Late = window.Late;
        SampleCount = window.Count;
        Ur = frame.UnstableRate;
        RecentUr = window.UnstableRate;
        MeanMs = SampleCount == 0 ? null : window.MeanMs;
        TailMs = frame.Window.Tails.Count == 0 ? null : frame.Window.Tails.MeanMs;
        HitTotal = frame.TimingCount;
        HitCount = Math.Min(frame.RecentTimings.Length, ((Span<HitTiming>)Hits).Length);
        frame.RecentTimings[^HitCount..].CopyTo(Hits);
    }
}
