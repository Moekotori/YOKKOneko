using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// The chart has already been transformed. External estimators run only on
// the selected chart and never participate in library sorting or scoring.
public interface IDanEstimator : IDisposable
{
    DanEstimate Estimate(PlayChart chart, ManiaModSet mods, CancellationToken token);
    void ReleaseResources();
}
