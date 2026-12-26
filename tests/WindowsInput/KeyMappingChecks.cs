using Godot;
using YokkoNeko.Windows.Input;

internal static class KeyMappingChecks
{
    public static void Run()
    {
        var physical = new (Key Key, ushort Scan, ushort Prefix)[]
        {
            (Key.D, 32, 0), (Key.F, 33, 0), (Key.J, 36, 0), (Key.K, 37, 0), (Key.Space, 57, 0),
            (Key.Kp4, 75, 0), (Key.Left, 75, 2), (Key.Kp8, 72, 0), (Key.Up, 72, 2),
            (Key.Enter, 28, 0), (Key.KpEnter, 28, 2), (Key.Slash, 53, 0), (Key.KpDivide, 53, 2),
            (Key.Insert, 82, 2), (Key.Kp0, 82, 0), (Key.F8, 66, 0), (Key.F13, 100, 0),
            (Key.F23, 110, 0), (Key.F24, 118, 0)
        };
        var codes = new HashSet<int>();
        foreach (var key in physical)
        {
            int binding = PhysicalScanCodes.Binding((int)key.Key);
            if (binding < 0 || !codes.Add(binding) || binding != PhysicalScanCodes.Packet(key.Scan, key.Prefix) ||
                binding != PhysicalScanCodes.Packet(key.Scan, (ushort)(key.Prefix | 1)))
                throw new InvalidOperationException($"Ambiguous physical key {key.Key}");
        }
        if (PhysicalScanCodes.Packet(0x45, 4) != -1 || PhysicalScanCodes.Packet(128, 0) != -1 ||
            PhysicalScanCodes.Binding((int)Key.Escape) != -1)
            throw new InvalidOperationException("Invalid scan or reserved key");
    }
}
