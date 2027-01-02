using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Autoplay;

// Optional, local to this Windows user. A reset event allows explicit Auto only.
// No model installation, path lookup or pipe wait on the gameplay thread.
internal static class MomoPlayer
{
    private const string Name = "YokkoNeko.Momo.v1";
    private const int Version = 0x314F4D4D;

    internal static bool Enabled(bool explicitAuto)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            if (!EventWaitHandle.TryOpenExisting(Name + ".Enabled", out var signal)) return false;
            using (signal) return explicitAuto || signal.WaitOne(0);
        }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static PlayInput[]? Generate(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        if (!mods.IsDeveloperAutoplay || mods.IsCinema) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        var ct = timeout.Token;
        try
        {
            using var pipe = new NamedPipeClientStream(".", Name, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, TokenImpersonationLevel.Identification);
            pipe.ConnectAsync(300, ct).GetAwaiter().GetResult();
            var request = Encode(chart, mods, ct);
            pipe.WriteAsync(request, ct).AsTask().GetAwaiter().GetResult();
            if (request.Length == 32) return null;
            byte[] header = new byte[8];
            pipe.ReadExactlyAsync(header, ct).AsTask().GetAwaiter().GetResult();
            int count = BitConverter.ToInt32(header, 4);
            if (BitConverter.ToInt32(header) != Version || count < 2 || count > 4 * chart.Count) return null;
            byte[] data = new byte[13 * count];
            pipe.ReadExactlyAsync(data, ct).AsTask().GetAwaiter().GetResult();
            var result = Decode(chart, data, ct);
            pipe.WriteAsync(new byte[] { (byte)(result == null ? 0 : 1) }, ct).AsTask().GetAwaiter().GetResult();
            return result;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException
            or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            return null; // Preserve the unranked, built-in Auto round on disconnect.
        }
    }

    private static ReadOnlyMemory<byte> Encode(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        bool supported = chart.Keys is >= 1 and <= 20 && chart.Count is > 0 and <= 200000 &&
            !mods.HasDynamicRate && !chart.HasStacks && !chart.HasMines && !chart.Bms.Manual;
        using var stream = new MemoryStream(32 + (supported ? 12 * chart.Count : 0));
        using var w = new BinaryWriter(stream);
        w.Write(Version);
        w.Write(chart.Keys);
        w.Write(supported ? chart.Count : 0);
        w.Write(chart.NormalHolds);
        w.Write(chart.OverallDifficulty);
        w.Write(mods.PlaybackRate);
        if (supported)
        {
            for (int lane = 0; lane < chart.Keys && supported; lane++)
            {
                token.ThrowIfCancellationRequested();
                foreach (var note in chart.Lane(lane))
                {
                    if (note.Kind != NoteKind.Normal) { supported = false; break; }
                    w.Write(note.StartMs);
                    w.Write(lane);
                    w.Write(note.IsHold ? note.EndMs : note.StartMs);
                }
            }
        }
        if (!supported || stream.Length != 32 + 12L * chart.Count)
        {
            stream.Position = 8;
            w.Write(0);
            stream.SetLength(32);
        }
        return stream.GetBuffer().AsMemory(0, (int)stream.Length);
    }

    internal static PlayInput[]? Decode(PlayChart chart, byte[] data, CancellationToken token)
    {
        if (data.Length == 0 || data.Length % 13 != 0 || data.Length / 13 > chart.Count * 4L) return null;
        var edges = new PlayInput[data.Length / 13];
        var pressed = new bool[chart.Keys];
        double last = chart.StartMs - 5000d;
        for (int i = 0, p = 0; i < edges.Length; i++, p += 13)
        {
            if ((i & 4095) == 0) token.ThrowIfCancellationRequested();
            double at = BitConverter.ToDouble(data, p);
            int lane = BitConverter.ToInt32(data, p + 8);
            int down = data[p + 12];
            if (!double.IsFinite(at) || at < last || at > chart.EndMs + 5000d ||
                (uint)lane >= chart.Keys || down > 1 || pressed[lane] == (down == 1)) return null;
            edges[i] = new(at, lane, pressed[lane] = down == 1);
            last = at;
        }
        return Array.IndexOf(pressed, true) < 0 ? edges : null;
    }
}
