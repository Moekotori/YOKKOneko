using System.Runtime.CompilerServices;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

// First-use compilation belongs on the opening thread before playback. The
// default handle cannot belong to a sample bank and never reaches its queue.
internal static class NativeSampleWarmup
{
    private static int prepared;

    internal static void Prepare(NativeAudioEngine engine, NativeAudioCore core)
    {
        if (!OperatingSystem.IsWindows() || !RuntimeFeature.IsDynamicCodeCompiled ||
            Interlocked.Exchange(ref prepared, 1) != 0) return;

        engine.TriggerPreparedSample(default, 0);
        Compile(core.TriggerSample);
        Compile(NativeAudioInterop.TriggerSampleWithGain);
        if (!engine.SupportsSampleTriggerTelemetry) return;
        engine.TriggerPreparedSample(default, 0, 1, 1, out _);
        Compile(core.TriggerSampleTraced);
        Compile(NativeAudioInterop.TriggerSampleTraced);
    }

    private static void Compile(Delegate method) =>
        RuntimeHelpers.PrepareMethod(method.Method.MethodHandle);
}
