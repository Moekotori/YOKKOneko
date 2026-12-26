using YokkoNeko.Windows.Input;

internal static class MidiPortChecks
{
    public static void Run()
    {
        // Enumeration does not open a player's MIDI inputs.
        for (uint id = 0; id < Math.Min(MidiPort.Count, 128); id++) _ = MidiPort.Name(id);
        using var port = new MidiPort();
        port.Capture(true);
        port.Push(0xf8);
        port.Push(0x00ffa0);
        if (port.Peek(out _)) throw new InvalidOperationException("Unexpected timing or pressure packet");
        long last = 0;
        for (int i = 0; i < 2400; i++)
        {
            int message = (i % 2 == 0 ? 0x7f3c90 : 0x003c80) | 9;
            port.Push(message);
            if (!port.Peek(out var packet) || packet.At < last || packet.Data != message || port.Lost)
                throw new InvalidOperationException("Incorrect MIDI data after ring wrap");
            last = packet.At;
            port.Pop();
        }
        port.Push(0x7f40b1);
        port.Capture(false);
        port.Push(0x003c80);
        if (port.Peek(out _)) throw new InvalidOperationException("Pending MIDI after reset");
        port.Capture(true);
        for (int i = 0; i < 1024; i++) port.Push(0x403c90);
        if (!port.Lost) throw new InvalidOperationException("Silent MIDI overflow");
    }
}
