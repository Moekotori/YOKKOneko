using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Difficulty;

public static class MinaCalc
{
    // The adapter constructs a private Calc per invocation. Keep just the
    // module shared until the managed assembly unloads, including editor reloads.
    private sealed class Module : SafeHandle
    {
        public Module() : base(IntPtr.Zero, true)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "neko_minacalc.dll");
            if (NativeLibrary.TryLoad(path, out var library)) SetHandle(library);
        }

        public override bool IsInvalid => handle == IntPtr.Zero;

        protected override bool ReleaseHandle()
        {
            NativeLibrary.Free(handle);
            return true;
        }

        public float[]? Invoke(string entry, Func<nint, float[]?> run) =>
            !IsInvalid && NativeLibrary.TryGetExport(handle, entry, out var address) ? run(address) : null;
    }

    private static readonly Lazy<Module> Library = new(() => new Module());

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Calculate(in PatternRow first, int count, int keys, float rate, [Out] float[] scores);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Score(in PatternRow first, int count, int keys, float rate, [Out] float[] scores, float accuracy);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Aggregate([In] float[] charts, int count, [Out] float[] scores);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Pressure(in PatternRow first, int count, int keys, float rate, [Out] float[] values, int capacity);

    public static float[]? TryPressure(PatternRows input, CancellationToken token)
    {
        if (input.Keys is not (4 or 7) || input.Rows.Length < 8) return null;
        return Invoke("neko_pressure_515_v1", token, address =>
        {
            var get = Marshal.GetDelegateForFunctionPointer<Pressure>(address);
            var rows = input.Rows;
            float seconds = rows[^1].Seconds / input.Rate;
            if (seconds is not (>= 0 and <= 1800)) return null;
            int stride = SectionPressure.Stride;
            var output = new float[((int)(seconds * 2) + 2) * stride];
            int bins = get(in rows[0], rows.Length, input.Keys, input.Rate, output, output.Length);
            if (bins <= 0 || bins > output.Length / stride) return null;
            Array.Resize(ref output, bins * stride);
            return output;
        });
    }

    public static float[]? TryRate(PatternRows input, CancellationToken token) => Measure(input, null, token);

    public static float[]? TryScore(PatternRows input, double accuracy, CancellationToken token) =>
        accuracy is > 0 and <= 1 ? Measure(input, (float)accuracy, token) : null;

    public static float[]? TryAggregate(float[] charts, CancellationToken token)
    {
        if (charts.Length == 0 || charts.Length % 7 != 0) return null;
        return Invoke("neko_player_515", token, address =>
        {
            var aggregate = Marshal.GetDelegateForFunctionPointer<Aggregate>(address);
            var values = new float[7];
            return aggregate(charts, charts.Length / 7, values) == 1 ? values : null;
        });
    }

    private static float[]? Measure(PatternRows input, float? accuracy, CancellationToken token)
    {
        if (input.Keys is not (4 or 7) || input.Rows.Length < 8) return null;
        // The previous 7K entry stripped the centre key. Never cache its output
        // under the shared-thumb revision, including on a stale installation.
        var entry = input.Keys == 7 ? "neko_seven_515_v1" : accuracy.HasValue ? "neko_ssr_515" : "neko_msd_515";
        return Invoke(entry, token, address =>
        {
            var scores = new float[8];
            var rows = input.Rows;
            int success = input.Keys == 7 || accuracy.HasValue
                ? Marshal.GetDelegateForFunctionPointer<Score>(address)(in rows[0], rows.Length, input.Keys, input.Rate, scores, accuracy ?? 0)
                : Marshal.GetDelegateForFunctionPointer<Calculate>(address)(in rows[0], rows.Length, input.Keys, input.Rate, scores);
            return success == 1 ? scores : null;
        });
    }

    private static float[]? Invoke(string entry, CancellationToken token, Func<nint, float[]?> run)
    {
        token.ThrowIfCancellationRequested();
        var result = Library.Value.Invoke(entry, run);
        token.ThrowIfCancellationRequested();
        return result;
    }
}
