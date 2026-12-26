using System.Runtime.InteropServices;
using Godot;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Input;

// Only this test process registers devices. Its message-only window cannot
// receive foreground key presses. No synthetic OS input is sent.
internal static class RegistrationChecks
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Device { public ushort Page, Usage; public uint Flags; public nint Target; }
    private static readonly uint Size = (uint)Marshal.SizeOf<Device>();

    public static void Run()
    {
        if (Read().Length != 0) throw new InvalidOperationException("Run in an isolated process");
        nint handle = CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, -3, 0, 0, 0);
        if (handle == 0) throw new InvalidOperationException("Cannot create owner window");
        nint other = 0;
        using var receiver = new RawLaneKeyboard(handle);
        int[] keys = [(int)Key.Left, (int)Key.Kp4, (int)Key.Enter, (int)Key.KpEnter];
        void Begin()
        {
            if (receiver.Begin(keys, new LaneInputQueue()) != 15 || !receiver.Connected)
                throw new InvalidOperationException("Receiver could not acquire all four lanes");
        }
        try
        {
            Begin();
            receiver.End();
            if (Read().Length != 0) throw new InvalidOperationException("Left a new registration behind");

            Register(2, 0);
            Register(6, 0, handle);
            Begin();
            receiver.End();
            var list = Read();
            if (list.Length != 2 || list.Single(d => d.Usage == 6).Target != handle ||
                list.Single(d => d.Usage == 2).Flags != 0)
                throw new InvalidOperationException("Original keyboard or mouse registration changed");

            // A different owner takes over during the round. Do not undo it,
            // or take over its registration on the next start.
            Begin();
            other = CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, -3, 0, 0, 0);
            if (other == 0) throw new InvalidOperationException("Cannot create second window");
            Register(6, 0, other);
            receiver.End();
            if (Read().Single(d => d.Usage == 6).Target != other || receiver.Begin(keys, new LaneInputQueue()) != 0)
                throw new InvalidOperationException("Replaced incompatible keyboard registration");
        }
        finally
        {
            receiver.End();
            if (other != 0) DestroyWindow(other);
            DestroyWindow(handle);
        }
    }

    private static void Register(ushort usage, uint flags, nint target = 0)
    {
        var device = new Device { Page = 1, Usage = usage, Flags = flags, Target = target };
        if (!RegisterRawInputDevices(in device, 1, Size)) throw new InvalidOperationException("Register failed");
    }

    private static Device[] Read()
    {
        uint n = 16;
        var devices = new Device[n];
        uint count = GetRegisteredRawInputDevices(devices, ref n, Size);
        if (count > devices.Length) throw new InvalidOperationException("Read registrations failed");
        return devices[..(int)count];
    }

    [DllImport("user32")] private static extern bool RegisterRawInputDevices(in Device device, uint count, uint size);
    [DllImport("user32")] private static extern uint GetRegisteredRawInputDevices([Out] Device[] devices, ref uint n, uint size);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint styleEx, string name, string title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
}
