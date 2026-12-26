using System;
using System.Runtime.InteropServices;
using System.Text;

namespace YokkoNeko.Windows.Input;

// Enumerate on opening the test, never on the input thread. Only use the two
// vendor collections of the wired M705. Never open a system keyboard or mouse.
internal static class KeyboardModels
{
    private const uint Hid = 2, DeviceName = 0x20000007;
    private const string Falchion = "#VID_0B05&PID_1C7D&";

    internal static (string Control, string Events)? FalchionAce75()
    {
        uint size = (uint)Marshal.SizeOf<Device>(), count = 0;
        if (GetRawInputDeviceList(null, ref count, size) != 0 || count is 0 or > 1024) return null;
        var devices = new Device[count];
        uint found = GetRawInputDeviceList(devices, ref count, size);
        if (found > devices.Length) return null;
        string? control = null, events = null;
        var path = new StringBuilder(512);
        for (int i = 0; i < found; i++)
        {
            if (devices[i].Type != Hid) continue;
            uint chars = (uint)path.Capacity;
            path.Clear();
            if (GetRawInputDeviceInfoW(devices[i].Handle, DeviceName, path, ref chars) == uint.MaxValue) continue;
            string name = path.ToString();
            if (name.Contains(Falchion + "MI_01#", StringComparison.OrdinalIgnoreCase))
            {
                if (control != null) return null;
                control = name;
            }
            if (name.Contains(Falchion + "MI_02&COL03#", StringComparison.OrdinalIgnoreCase))
            {
                if (events != null) return null;
                events = name;
            }
        }
        return control != null && events != null ? (control, events) : null;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Device { public nint Handle; public uint Type; }
    [DllImport("user32")] private static extern uint GetRawInputDeviceList([Out] Device[]? devices, ref uint count, uint size);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetRawInputDeviceInfoW(nint device, uint command, [Out] StringBuilder data, ref uint chars);
}
