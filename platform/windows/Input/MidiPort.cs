using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace YokkoNeko.Windows.Input;

// WinMM supplies short messages in the low three bytes. Keep Godot, device
// management and decoding off the driver callback, including on errors.
internal sealed class MidiPort : IDisposable
{
    internal readonly record struct Packet(long At, int Data);
    private const int Mask = 1023;
    private readonly Packet[] queue = new Packet[Mask + 1];
    private readonly MidiCallback receive;
    private nint handle;
    private int read, write, writing;
    private volatile bool lost;
    private volatile bool active;
    public bool Lost => lost;
    public static uint Count => midiInGetNumDevs();

    internal MidiPort() => receive = Receive;

    public static string Name(uint id) =>
        midiInGetDevCapsW(id, out var info, (uint)Marshal.SizeOf<Caps>()) == 0 ? info.Name : "";

    public static MidiPort? Open(uint id)
    {
        var port = new MidiPort();
        if (midiInOpen(out port.handle, id, port.receive, 0, 0x30000 /* CALLBACK_FUNCTION */) != 0)
            return null;
        if (midiInStart(port.handle) == 0) return port;
        port.Dispose();
        return null;
    }

    private void Receive(nint device, uint message, nuint instance, nuint data, nuint time)
    {
        if (message is 0x3c2 or 0x3c5) lost = true; // MIM_CLOSE / MIM_ERROR
        if (message is 0x3c3 or 0x3cc) Push((int)data); // MIM_DATA / MIM_MOREDATA
    }

    internal void Push(int data)
    {
        int status = data & 255;
        if (!active || lost || (status >> 4 is not (8 or 9 or 11) && status != 0xff)) return;
        if (Interlocked.Exchange(ref writing, 1) != 0) { lost = true; return; }
        int next = (write + 1) & Mask;
        if (next == Volatile.Read(ref read)) lost = true;
        else
        {
            queue[write] = new(Stopwatch.GetTimestamp(), data);
            Volatile.Write(ref write, next);
        }
        Volatile.Write(ref writing, 0);
    }

    public bool Peek(out Packet packet)
    {
        packet = default;
        if (read == Volatile.Read(ref write)) return false;
        packet = queue[read];
        return true;
    }

    public void Pop() => Volatile.Write(ref read, (read + 1) & Mask);
    public void Capture(bool enabled)
    {
        active = false;
        Volatile.Write(ref read, Volatile.Read(ref write));
        active = enabled;
    }

    public void Dispose()
    {
        if (handle == 0) return;
        active = false;
        midiInStop(handle);
        midiInReset(handle);
        midiInClose(handle);
        handle = 0;
        GC.KeepAlive(receive);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Caps
    {
        public ushort Manufacturer, Product;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Support;
    }

    private delegate void MidiCallback(nint device, uint message, nuint instance, nuint data, nuint time);
    [DllImport("winmm")] private static extern uint midiInGetNumDevs();
    [DllImport("winmm", ExactSpelling = true)] private static extern uint midiInGetDevCapsW(nuint id, out Caps caps, uint size);
    [DllImport("winmm")] private static extern uint midiInOpen(out nint port, uint id, MidiCallback callback, nuint instance, uint flags);
    [DllImport("winmm")] private static extern uint midiInStart(nint port);
    [DllImport("winmm")] private static extern uint midiInStop(nint port);
    [DllImport("winmm")] private static extern uint midiInReset(nint port);
    [DllImport("winmm")] private static extern uint midiInClose(nint port);
}
