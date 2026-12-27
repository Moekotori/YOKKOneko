using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// Test panel lifetime only. Serialise restarts so an old response cannot
// satisfy a new request. No HID calls on the UI or gameplay input threads.
internal sealed class FalchionMonitor : IKeyTravelMonitor
{
    private static readonly SemaphoreSlim Port = new(1, 1);
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private volatile KeyTravelSettings? settings;
    private volatile bool failed;
    private int disposed;
    private readonly object sampleLock = new();
    private long lastSample;
    private int depth = -1, peak = -1;

    public KeyTravelSettings? Settings => settings;
    public bool Failed => failed || worker.IsFaulted;
    public KeyTravelSample Sample
    {
        get
        {
            lock (sampleLock)
                return new(Stopwatch.GetElapsedTime(lastSample).TotalMilliseconds <= 500 ? depth : -1, peak);
        }
    }

    public FalchionMonitor(int[] keys, int selected)
    {
        var positions = Array.ConvertAll(keys, FalchionKeys.Position);
        int watch = (uint)selected < positions.Length ? positions[selected] : 0;
        worker = Task.Run(() => RunAsync(positions, watch, stop.Token));
    }

    private async Task RunAsync(int[] positions, int watch, CancellationToken token)
    {
        try
        {
            await Port.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var endpoints = KeyboardModels.FalchionAce75() ?? throw new IOException("issue.device.missing");
                using var control = Open(endpoints.Control, true);
                using var events = Open(endpoints.Events, false);
                var reports = new FalchionReports(control);
                var buffer = new byte[21];
                while (!token.IsCancellationRequested)
                {
                    var current = await reports.ReadAsync(positions, token).ConfigureAwait(false);
                    if (watch > 0) await reports.SubscribeAsync(watch, token).ConfigureAwait(false);
                    settings = current;
                    // Gear Link refreshes its temporary notification every 30 s.
                    using var refresh = CancellationTokenSource.CreateLinkedTokenSource(token);
                    refresh.CancelAfter(TimeSpan.FromSeconds(25));
                    try
                    {
                        while (!refresh.IsCancellationRequested)
                        {
                            int size = await events.ReadAsync(buffer, refresh.Token).ConfigureAwait(false);
                            if (size != buffer.Length) throw new IOException("issue.device.disconnected");
                            if (buffer[0] != 3) continue;
                            if (buffer[1] is 0x75 or 0x76 or 0x77 or 0x7c or 0x7d) break;
                            if (!FalchionReports.TryDepth(buffer, watch, out int value)) continue;
                            lock (sampleLock)
                            {
                                depth = value;
                                peak = Math.Max(peak, value);
                                lastSample = Stopwatch.GetTimestamp();
                            }
                        }
                    }
                    catch (OperationCanceledException) when (refresh.IsCancellationRequested) { }
                }
            }
            finally { Port.Release(); }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException
            or InvalidDataException or NotSupportedException or ArgumentException)
        {
            failed = !token.IsCancellationRequested;
        }
    }

    private static FileStream Open(string path, bool control)
    {
        var handle = CreateFileW(path, control ? 0xc0000000u : 0x80000000u, 3, 0, 3, 0x40000000, 0);
        try
        {
            if (handle.IsInvalid) throw new IOException("issue.device.missing");
            return new FileStream(handle, control ? FileAccess.ReadWrite : FileAccess.Read, 1, true);
        }
        catch { handle.Dispose(); throw; }
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security,
        uint creation, uint flags, nint template);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel();
        _ = worker.ContinueWith(task =>
        {
            _ = task.Exception;
            stop.Dispose();
        }, TaskScheduler.Default);
    }
}
