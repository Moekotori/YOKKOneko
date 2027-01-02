using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// The detail sheet requests this only when shown. Never wait for Mixed to save
// a score or use a live selection to estimate a replay's transformed notes.
public partial class ResultDan : RefCounted
{
    [Signal] public delegate void LoadedEventHandler(Dictionary levels);
    private Func<CancellationToken, DanEstimate>? resolve;
    private CancellationTokenSource? pending;

    internal static void Attach(Dictionary data, PlayChart chart, ManiaModSet mods,
        IDanEstimator? estimator, MsdCalculator? calculator, ChartDifficulty? rating)
    {
        if (!RoundDan.Supported(chart)) return;
        data["dan_source"] = new ResultDan
        {
            resolve = token => RoundDan.Estimate(chart, mods, estimator, calculator, rating, token)
        };
    }

    public async void Request()
    {
        if (resolve is not { } work || pending != null) return;
        using var request = pending = new();
        try
        {
            var dan = await Task.Run(() => work(request.Token), request.Token);
            if (request.IsCancellationRequested) return;
            EmitSignal(SignalName.Loaded, new Dictionary
            {
                ["reform"] = dan.Reform ?? "", ["regular"] = dan.Regular ?? "", ["ln_dan"] = dan.LongNote ?? ""
            });
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is not OutOfMemoryException) { IssueLog.Warn(ex); }
        finally { pending = null; resolve = null; }
    }

    public void Cancel()
    {
        pending?.Cancel();
        resolve = null;
    }
}
