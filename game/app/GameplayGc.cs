using System;
using System.Runtime;

namespace YokkoNeko.App;

// A single active round owns the desktop game's latency hint. Only borrow
// the normal interactive setting and never force a synchronous collection.
internal sealed class GameplayGc
{
    private bool changed;

    public void SetPlaying(bool playing)
    {
        if (playing == changed) return;
        var expected = playing ? GCLatencyMode.Interactive : GCLatencyMode.SustainedLowLatency;
        changed = false;
        if (GCSettings.LatencyMode != expected) return;
        try
        {
            GCSettings.LatencyMode = playing ? GCLatencyMode.SustainedLowLatency : GCLatencyMode.Interactive;
            changed = playing && GCSettings.LatencyMode == GCLatencyMode.SustainedLowLatency;
        }
        catch (InvalidOperationException) { } // Another owner entered a no-GC region.
    }
}
