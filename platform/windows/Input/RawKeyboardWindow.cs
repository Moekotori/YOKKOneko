using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// One message-only window per active round or key test. No background input or polling.
// Only the keyboard registration is borrowed. Leave Godot's mouse and legacy key messages alone.
internal sealed class RawKeyboardWindow(nint owner, int[] lanes, LaneInputQueue inputs) : IDisposable
{
    private const uint Input = 0xff, DeviceChange = 0xfe, DeviceNotify = 0x2000, Stop = 0x8001;
    private const uint Remove = 1, PageOnly = 0x20;
    private static readonly uint DeviceSize = (uint)Marshal.SizeOf<Device>();
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<Packet>();
    private readonly Device[] registrations = new Device[16];
    private readonly RawKeySources sources = new(inputs);
    private readonly ManualResetEventSlim ready = new();
    private Thread thread = null!;
    private volatile bool stopping;
    private nint window;
    private volatile bool registered;

    internal static RawKeyboardWindow? Open(nint owner, int[] lanes, LaneInputQueue inputs)
    {
        if (owner == 0) return null;
        var capture = new RawKeyboardWindow(owner, lanes, inputs);
        capture.thread = new Thread(capture.Run)
        {
            IsBackground = true, Name = "YOKKO lane input", Priority = ThreadPriority.AboveNormal
        };
        capture.thread.Start();
        if (capture.ready.Wait(250) && capture.registered) return capture;
        capture.Dispose();
        return null;
    }

    private static bool TryReadRegistration(Device[] registrations, out Device device)
    {
        uint count = (uint)registrations.Length;
        uint found = GetRegisteredRawInputDevices(registrations, ref count, DeviceSize);
        // A successful empty enumeration needs an explicit removal on exit.
        // A failed enumeration or a whole-page reservation must be left alone.
        device = new Device { Page = 1, Usage = 6, Flags = Remove };
        if (found > registrations.Length) return false;
        for (int i = 0; i < found; i++)
        {
            if (registrations[i].Page != 1) continue;
            if (registrations[i].Usage == 0 && (registrations[i].Flags & PageOnly) != 0) return false;
            if (registrations[i].Usage == 6) device = registrations[i];
        }
        return true;
    }

    // Windows may omit RIDEV_DEVNOTIFY when reading back a registration.
    // Only our receiver can own this private message window.
    internal bool OwnsKeyboard() => registered && TryReadRegistration(registrations, out var current) &&
        current.Target == window;

    private void Run()
    {
        // Keep the registration and restoration on the window's thread. A
        // receiver failure must restore the original target before destroying it.
        var devices = new Device[16];
        Device original = default;
        try
        {
            if (!TryReadRegistration(devices, out original) || original.Flags is not (0 or Remove) ||
                (original.Target != 0 && original.Target != owner)) return;
            if (RuntimeFeature.IsDynamicCodeCompiled)
            {
                RuntimeHelpers.PrepareMethod(((Action<nint, long>)Read).Method.MethodHandle);
                RuntimeHelpers.PrepareMethod(((Action<nint, long, int, bool>)sources.Capture).Method.MethodHandle);
            }
            window = CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, -3 /* HWND_MESSAGE */, 0, 0, 0);
            if (window == 0 || stopping) return;
            var target = new Device { Page = 1, Usage = 6, Target = window, Flags = DeviceNotify };
            if (!RegisterRawInputDevices(in target, 1, DeviceSize)) return;
            registered = true;
            ready.Set();
            while (!stopping && GetMessageW(out var message, 0, 0, 0) > 0)
            {
                if (message.Id == Stop) break;
                if (message.Id == Input && message.Param == 0)
                {
                    long timestamp = Stopwatch.GetTimestamp();
                    try
                    {
                        if (GetForegroundWindow() == owner)
                            Read(message.Data, timestamp);
                    }
                    finally
                    {
                        // Foreground WM_INPUT requires default processing to free the packet.
                        DefWindowProcW(window, message.Id, message.Param, message.Data);
                    }
                }
                else
                {
                    if (message.Id == DeviceChange && message.Param == 2)
                        sources.Removed(message.Data);
                    DispatchMessageW(in message);
                }
            }
        }
        catch (Exception)
        {
            // Startup failure falls back to Godot. Runtime failure pauses instead.
            if (registered) inputs.Invalidate();
        }
        finally
        {
            if (registered)
            {
                registered = false;
                if (!stopping) inputs.Invalidate();
                if (TryReadRegistration(devices, out var current) && current.Target == window)
                    RegisterRawInputDevices(in original, 1, DeviceSize);
            }
            else ready.Set();
            if (window != 0) DestroyWindow(window);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Read(nint data, long timestamp)
    {
        uint bytes = PacketSize;
        if (GetRawInputData(data, 0x10000003, out var raw, ref bytes, HeaderSize) != PacketSize ||
            raw.Header.Type != 1 || raw.Scan == 0xff)
        {
            inputs.Invalidate();
            return;
        }
        int scan = PhysicalScanCodes.Packet(raw.Scan, raw.Flags);
        if (scan < 0 || lanes[scan] < 0) return;
        sources.Capture(raw.Header.Device, timestamp, lanes[scan], (raw.Flags & 1) == 0);
    }

    public void Dispose()
    {
        if (stopping) return;
        stopping = true;
        if (registered && window != 0) PostMessageW(window, Stop, 0, 0);
        if (thread.Join(250)) ready.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)] private struct Device { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] private struct Header { public uint Type, Size; public nint Device, Param; }
    [StructLayout(LayoutKind.Sequential)] private struct Packet
    {
        public Header Header;
        public ushort Scan, Flags, Reserved, VirtualKey;
        public uint Message, Extra;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint Param;
        public nint Data;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("user32")] private static extern bool RegisterRawInputDevices(in Device device, uint count, uint size);
    [DllImport("user32")] private static extern uint GetRegisteredRawInputDevices([Out] Device[] devices, ref uint count, uint size);
    [DllImport("user32")] private static extern uint GetRawInputData(nint handle, uint command, out Packet packet, ref uint size, uint header);
    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint styleEx, string name, string title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32")] private static extern int GetMessageW(out Message message, nint window, uint min, uint max);
    [DllImport("user32")] private static extern nint DispatchMessageW(in Message message);
    [DllImport("user32")] private static extern nint DefWindowProcW(nint window, uint id, nuint param, nint data);
    [DllImport("user32")] private static extern bool PostMessageW(nint window, uint id, nuint param, nint data);
}
