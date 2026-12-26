using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Difficulty;

public static class MinaCalc
{
    private static readonly SemaphoreSlim Worker = new(1, 1);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Calculate(in PatternRow first, int count, int keys, float rate, [Out] float[] scores);

    public static float[]? TryRate(PatternRows input, CancellationToken token)
    {
        // v515 drops the middle lane. Keep the all-lane estimate when it carries
        // a third or more of the notes, including centre-only jacks.
        if (input.Keys is not (4 or 7) || input.Rows.Length < 8 || input.CentreRatio >= 1d / 3)
            return null;
        nint library = 0;
        Worker.Wait(token);
        try
        {
            token.ThrowIfCancellationRequested();
            // Godot can load the managed assembly from memory, leaving Assembly.Location empty.
            var path = Path.Combine(AppContext.BaseDirectory, "neko_minacalc.dll");
            if (!NativeLibrary.TryLoad(path, out library) ||
                !NativeLibrary.TryGetExport(library, "neko_msd_515", out var address)) return null;
            var calculate = Marshal.GetDelegateForFunctionPointer<Calculate>(address);
            var scores = new float[8];
            var rows = input.Rows;
            return calculate(in rows[0], rows.Length, input.Keys, input.Rate, scores) == 1 ? scores : null;
        }
        finally
        {
            if (library != 0) NativeLibrary.Free(library);
            Worker.Release();
        }
    }
}
