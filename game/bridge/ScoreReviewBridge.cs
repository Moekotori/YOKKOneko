using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

public partial class ScoreReviewBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Dictionary details);
    private CancellationTokenSource? pending;

    public async void Read(SongCatalog catalog, int index, string path)
    {
        Cancel();
        using var request = pending = new();
        try
        {
            var entry = catalog.Selected(index);
            var settings = catalog.Stars;
            var profile = ProjectSettings.GlobalizePath("user://song-select");
            var review = await Task.Run(() => ScoreReview.Read(entry, profile, path, settings.Algorithm,
                settings.Calculator, request.Token), request.Token);
            if (pending != request) return;
            var data = Pack(review);
            ResultDan.Attach(data, review.Chart, review.Replay.Mods, catalog.DanEstimator, settings.Calculator, review.Rating);
            EmitSignal(SignalName.Loaded, data);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending != request) return;
            IssueLog.Warn(e);
            EmitSignal(SignalName.Loaded, new Dictionary());
        }
        finally { if (pending == request) pending = null; }
    }

    private static Dictionary Pack(ScoreReview review)
    {
        var (chart, replay, judge, rating) = review;
        var mods = replay.Mods;
        Dictionary data = new()
        {
            ["layout"] = chart.Bms == default ? $"{chart.Keys}K" : chart.Bms.Label,
            ["objects"] = chart.Count, ["holds"] = chart.NormalHolds, ["end"] = chart.EndMs,
            ["rate"] = mods.HasDynamicRate ? 0 : mods.PlaybackRate,
            ["multiplier"] = mods.ScoreMultiplier, ["offset_ms"] = replay.RecordedOffsetMs ?? 0,
            ["mods"] = string.Join("  ", mods.DisplayLabels)
        };
        if (rating is { } difficulty)
        {
            data["stars"] = difficulty.Stars;
            data["star_system"] = ChartDifficulty.Name(difficulty.Algorithm);
            data["unit"] = SongCatalog.RatingUnit(difficulty.Algorithm, difficulty.Stars);
        }
        RoundResults.AddPerformance(data, judge);
        return data;
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
