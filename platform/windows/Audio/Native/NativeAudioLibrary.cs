using System.Reflection;
using System.Runtime.InteropServices;

namespace YokkoNeko.Windows.Audio.Native;

internal static class NativeAudioLibrary
{
    private static readonly object sync = new();
    private static volatile nint loadedHandle;
    private static int sampleTelemetrySupport = -1;

    internal static void EnsureLoaded()
    {
        // Android resolves the packaged .so via the loader. iOS links the same ABI into the app.
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS()) return;
        if (loadedHandle != 0)
            return;

        lock (sync)
        {
            if (loadedHandle != 0)
                return;

            string? libraryPath = findLibraryPath();
            if (libraryPath == null)
                throw new NativeAudioException(
                    "Yokko native audio library was not found. Build it with scripts/build-audio.ps1.");

            var handle = NativeLibrary.Load(libraryPath);
            try
            {
                NativeLibrary.SetDllImportResolver(typeof(NativeAudioInterop).Assembly, resolve);
                loadedHandle = handle;
            }
            catch
            {
                NativeLibrary.Free(handle);
                throw;
            }
        }
    }

    internal static bool IsAvailable
    {
        get
        {
            if (!OperatingSystem.IsWindows() && !OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS())
                return false;

            try
            {
                EnsureLoaded();
                return NativeAudioInterop.GetAbiVersion()
                       == NativeAudioInterop.AbiVersion;
            }
            catch
            {
                return false;
            }
        }
    }

    internal static bool HasSampleTriggerTelemetry
    {
        get
        {
            if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
                return NativeAudioInterop.GetSampleTelemetryAbiVersion() == NativeAudioInterop.SampleTelemetryAbiVersion;
            EnsureLoaded();
            int cached = Volatile.Read(ref sampleTelemetrySupport);
            if (cached >= 0)
                return cached != 0;

            bool supported =
                NativeLibrary.TryGetExport(
                    loadedHandle,
                    "yokko_audio_get_sample_telemetry_abi_version",
                    out _)
                && NativeLibrary.TryGetExport(
                    loadedHandle,
                    "yokko_audio_trigger_sample_traced",
                    out _)
                && NativeLibrary.TryGetExport(
                    loadedHandle,
                    "yokko_audio_try_dequeue_sample_telemetry",
                    out _)
                && NativeLibrary.TryGetExport(
                    loadedHandle,
                    "yokko_audio_get_sample_telemetry_status",
                    out _)
                && NativeAudioInterop.GetSampleTelemetryAbiVersion()
                   == NativeAudioInterop.SampleTelemetryAbiVersion;
            Volatile.Write(ref sampleTelemetrySupport, supported ? 1 : 0);
            return supported;
        }
    }

    private static nint resolve(
        string libraryName,
        Assembly assembly,
        DllImportSearchPath? searchPath)
        => string.Equals(
            libraryName,
            NativeAudioInterop.LibraryName,
            StringComparison.Ordinal)
            ? loadedHandle
            : 0;

    private static string? findLibraryPath()
    {
        // Godot hosts .NET inside the engine process. Resolve relative to
        // the adapter assembly, not the editor executable or working directory.
        var directory = Path.GetDirectoryName(typeof(NativeAudioLibrary).Assembly.Location);
        foreach (var root in new[] { directory, AppContext.BaseDirectory })
        {
            if (string.IsNullOrEmpty(root))
                continue;
            var dll = Path.Combine(root, "yokko_audio_native.dll");
            if (File.Exists(dll))
                return dll;
        }
        return null;
    }
}
