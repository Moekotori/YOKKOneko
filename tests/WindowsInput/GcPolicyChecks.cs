using System.Runtime;
using YokkoNeko.App;

internal static class GcPolicyChecks
{
    public static void Run()
    {
        var policy = new GameplayGc();
        var before = GCSettings.LatencyMode;
        try
        {
            policy.SetPlaying(true);
            policy.SetPlaying(true);
            var during = GCSettings.LatencyMode;
            policy.SetPlaying(false);
            policy.SetPlaying(false);
            if (before != GCSettings.LatencyMode) throw new InvalidOperationException("GC mode leaked");
            policy.SetPlaying(true);
            GCSettings.LatencyMode = GCLatencyMode.Batch;
            policy.SetPlaying(false);
            policy.SetPlaying(true);
            if (GCSettings.LatencyMode != GCLatencyMode.Batch)
                throw new InvalidOperationException("Overrode an existing GC policy");
            Console.WriteLine($"Gameplay GC {before} -> {during} -> {before}");
        }
        finally { GCSettings.LatencyMode = before; }
    }
}
