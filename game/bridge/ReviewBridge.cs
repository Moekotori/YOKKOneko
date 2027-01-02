using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Owned by the trial panel. Cached values are small display snapshots, never
// judges or settings. The panel is short-lived even if a score is revisited.
public partial class ReviewBridge : Node
{
    [Signal] public delegate void EvaluatedEventHandler(Dictionary summary);
    private readonly System.Collections.Generic.Dictionary<(JudgementProfile, int), Dictionary> cache = new();
    private ReplayStudy? study;
    private JudgementSource source;
    private CancellationTokenSource? pending;

    public Dictionary Begin(PlayBridge round)
    {
        End();
        study = round.Review();
        if (study == null) return new();
        source = round.Source;
        Array<string> labels = [];
        Array<bool> tailOptions = [];
        foreach (var style in Enum.GetValues<JudgeStyle>())
        {
            var profile = study.Select(style, source, true);
            labels.Add(profile.Label(study.OverallDifficulty));
            tailOptions.Add(study.CanJudgeTails && profile.SupportsTailToggle);
        }
        return new()
        {
            ["labels"] = labels, ["original"] = (int)study.Original.Style,
            ["tails"] = !study.Original.SupportsTailToggle || study.Original.JudgeTails, ["tail_options"] = tailOptions
        };
    }

    public async void Recalculate(int style, bool tails, int adjustment)
    {
        CancelTrial();
        if (study is not { } take || !Enum.IsDefined((JudgeStyle)style) || adjustment is < -1000 or > 1000) return;
        var profile = take.Select((JudgeStyle)style, source, tails);
        var key = (profile, adjustment);
        if (cache.TryGetValue(key, out var ready))
        {
            EmitSignal(SignalName.Evaluated, ready);
            return;
        }
        using var job = new CancellationTokenSource();
        pending = job;
        try
        {
            if (adjustment != 0) await Task.Delay(100, job.Token);
            var judge = await Task.Run(() => take.Evaluate(profile, adjustment, job.Token), job.Token);
            if (job.IsCancellationRequested || pending != job) return;
            Dictionary summary = new()
            {
                ["o2_score"] = judge.O2?.Score ?? -1, ["score"] = judge.Score, ["accuracy"] = judge.Result.Accuracy * 100, ["combo"] = judge.Result.MaxCombo,
                ["miss"] = judge.Result.Mistakes, ["grades"] = JudgementBridge.Breakdown(judge),
                ["score_details"] = JudgementBridge.ScoreDetails(judge),
                ["performance"] = PerformanceBreakdown.Pack(judge.Analysis!),
                ["histogram"] = judge.Analysis!.Histogram(), ["curve"] = judge.Analysis.Curve(),
                ["hits"] = judge.Analysis.Hits, ["median"] = judge.Analysis.MedianMs, ["failure"] = judge.Health.Failed.ToString()
            };
            if (cache.Count >= 12) cache.Clear();
            cache.Add(key, summary);
            EmitSignal(SignalName.Evaluated, summary);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!job.IsCancellationRequested)
            {
                IssueLog.Warn(ex);
                EmitSignal(SignalName.Evaluated, new Dictionary());
            }
        }
        finally { if (pending == job) pending = null; }
    }

    public void CancelTrial()
    {
        pending?.Cancel();
        pending = null;
    }

    public void End()
    {
        CancelTrial();
        cache.Clear();
        study = null;
    }

    public override void _ExitTree() => End();
}
