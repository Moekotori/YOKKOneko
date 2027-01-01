using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One lazy timed difficulty per transformed chart, shared by all PP readouts.
// The worker never retains the live frame or touches the session's judge.
public sealed class LivePerformance : IDisposable
{
    private PlayChart? chart;
    private ManiaModSet? mods;
    private CancellationTokenSource? cancel;
    private Task<ManiaPerformance>? preparation;
    private Result previous;
    private int objectMs;
    private int value;
    public int Maximum { get; private set; } = -1;

    public void Prepare(PlayChart source, ManiaModSet options)
    {
        if (chart == source && mods == options) return;
        Dispose();
        chart = source;
        mods = options;
        previous = default;
        value = 0;
        Maximum = -1;
        cancel = new();
        var token = cancel.Token;
        preparation = Task.Run(() => new ManiaPerformance(source, options, token), token);
    }

    public int Read(PlayFrame frame)
    {
        if (preparation is not { IsCompletedSuccessfully: true } ready) return -1;
        if (Maximum < 0)
            Maximum = (int)Math.Round(ready.Result.Maximum(frame.Rules.SplitHold), MidpointRounding.AwayFromZero);
        if (previous != frame.Result || objectMs != frame.FurthestHeadMs)
        {
            previous = frame.Result;
            objectMs = frame.FurthestHeadMs;
            value = (int)Math.Round(ready.Result.Estimate(objectMs, previous), MidpointRounding.AwayFromZero);
        }
        return value;
    }

    public void Dispose()
    {
        cancel?.Cancel();
        cancel?.Dispose();
        cancel = null;
        chart = null;
        mods = null;
        preparation = null;
    }
}
