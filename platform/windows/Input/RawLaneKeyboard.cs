using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// Godot registers the keyboard alongside its mouse. Observe its foreground WM_INPUT on
// the game window, then pass the original message on, including DefWindowProc cleanup.
// The window, subclass, capture and consumer all belong to the game thread.
public sealed class RawLaneKeyboard(nint owner) : IRoundKeyboard
{
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<Packet>();
    private static readonly WindowProc Observer = Receive;
    private readonly int[] scanToLane = new int[128];
    private LaneInputQueue? capture;
    private GCHandle reference;
    private long lastTimestamp;
    public string Status { get; private set; } = "idle";

    // Physical ASCII codes are US positions in Godot, irrespective of the active input language.
    private static int ScanCode(int key)
    {
        const string top = "1234567890-=", upper = "QWERTYUIOP[]", home = "ASDFGHJKL;'", lower = "ZXCVBNM,./";
        if (key < 32 || key > 126) return -1;
        char c = (char)key;
        int index = top.IndexOf(c);
        if (index >= 0) return 2 + index;
        index = upper.IndexOf(c);
        if (index >= 0) return 16 + index;
        index = home.IndexOf(c);
        if (index >= 0) return 30 + index;
        index = lower.IndexOf(c);
        if (index >= 0) return 44 + index;
        return c switch { ' ' => 57, (char)96 => 41, '\\' => 43, _ => -1 };
    }

    public int Begin(int[] physicalKeys)
    {
        End();
        if (owner == 0 || !HasKeyboard()) { Status = "engine-input"; return 0; }
        Array.Fill(scanToLane, -1);
        int mask = 0;
        for (int i = 0; i < Math.Min(physicalKeys.Length, 7); i++)
        {
            int scan = ScanCode(physicalKeys[i]);
            if (scan < 0) continue;
            scanToLane[scan] = i;
            mask |= 1 << i;
        }
        if (mask == 0) { Status = "unsupported-bindings"; return 0; }
        if (!reference.IsAllocated)
        {
            reference = GCHandle.Alloc(this);
            if (!SetWindowSubclass(owner, Observer, Id, 0))
            {
                reference.Free();
                Status = "window-unavailable";
                return 0;
            }
        }
        capture = new();
        lastTimestamp = Stopwatch.GetTimestamp();
        Status = "ready";
        return mask;
    }

    private nuint Id => (nuint)GCHandle.ToIntPtr(reference);
    public void End()
    {
        capture = null;
        Status = "idle";
        if (reference.IsAllocated && RemoveWindowSubclass(owner, Observer, Id)) reference.Free();
    }

    public void Dispose() => End();
    public bool Overflowed => capture?.Overflowed == true;
    public bool TryRead(long through, out LaneInput input)
    {
        input = default;
        return capture?.TryRead(through, out input) == true;
    }

    private bool HasKeyboard()
    {
        uint n = 0, size = (uint)Marshal.SizeOf<Device>();
        if (GetRegisteredRawInputDevices(null, ref n, size) == uint.MaxValue || n is 0 or > 256) return false;
        var devices = new Device[n];
        if (GetRegisteredRawInputDevices(devices, ref n, size) == uint.MaxValue) return false;
        foreach (var item in devices)
            if (item.Page == 1 && item.Usage == 6 && (item.Target == 0 || item.Target == owner)) return true;
        return false;
    }

    private static nint Receive(nint window, uint message, nuint param, nint data, nuint id, nuint context)
    {
        if (message == 0xff && param == 0 || message == 0x82) // WM_INPUT (foreground) / WM_NCDESTROY
        {
            var self = (RawLaneKeyboard)GCHandle.FromIntPtr((nint)id).Target!;
            if (message == 0x82)
            {
                self.capture?.Invalidate();
                RemoveWindowSubclass(window, Observer, id);
                self.reference.Free();
            }
            else if (self.capture is { } queue && GetForegroundWindow() == window)
            {
                try { self.ReadPacket(data, queue); }
                catch (Exception) { queue.Invalidate(); } // Never unwind through the Win32 dispatch chain.
            }
        }
        return DefSubclassProc(window, message, param, data);
    }

    private void ReadPacket(nint data, LaneInputQueue queue)
    {
        uint bytes = HeaderSize;
        // A raw mouse or HID packet may be much larger than a keyboard packet.
        if (ReadHeader(data, 0x10000005, out var header, ref bytes, HeaderSize) != HeaderSize)
        {
            queue.Invalidate();
            return;
        }
        if (header.Type != 1) return;
        bytes = PacketSize;
        if (GetRawInputData(data, 0x10000003, out var raw, ref bytes, HeaderSize) != PacketSize)
        {
            queue.Invalidate();
            return;
        }
        if (raw.Scan >= 128 || (raw.Flags & 6) != 0 || scanToLane[raw.Scan] < 0) return;
        // GetMessageTime is the enqueue time in wrapping system milliseconds.
        // Project its age onto the same QPC axis as the audio endpoint.
        long now = Stopwatch.GetTimestamp();
        uint age = unchecked(GetTickCount() - (uint)GetMessageTime());
        if (age > 5000) { queue.Invalidate(); return; }
        lastTimestamp = Math.Max(lastTimestamp, now - age * Stopwatch.Frequency / 1000);
        queue.Capture(lastTimestamp, scanToLane[raw.Scan], (raw.Flags & 1) == 0);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Device { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] private struct Header { public uint Type, Size; public nint Device, Param; }
    [StructLayout(LayoutKind.Sequential)] private struct Packet
    {
        public Header Header;
        public ushort Scan, Flags, Reserved, VirtualKey;
        public uint Message, Extra;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint hwnd, uint msg, nuint wParam, nint lParam, nuint id, nuint context);
    [DllImport("comctl32")] private static extern bool SetWindowSubclass(nint hwnd, WindowProc proc, nuint id, nuint data);
    [DllImport("comctl32")] private static extern bool RemoveWindowSubclass(nint hwnd, WindowProc proc, nuint id);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wParam, nint lParam);
    [DllImport("user32")] private static extern uint GetRegisteredRawInputDevices([Out] Device[]? devices, ref uint count, uint size);
    [DllImport("user32", EntryPoint = "GetRawInputData")]
    private static extern uint ReadHeader(nint handle, uint command, out Header header, ref uint size, uint headerBytes);
    [DllImport("user32")] private static extern uint GetRawInputData(nint handle, uint command, out Packet packet, ref uint size, uint header);
    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] private static extern int GetMessageTime();
    [DllImport("kernel32")] private static extern uint GetTickCount();
}
