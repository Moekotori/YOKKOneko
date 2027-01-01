using YokkoNeko.Runtime.Play;

internal static class ControllerChecks
{
    public static void Run()
    {
        const string pad = "1:Arcade", piano = "2:Keys:USB";
        var edges = new List<(DeviceKey Key, bool Down, long At)>();
        var input = new ControllerButtons((key, down, at) => edges.Add((key, down, at)));
        var a = new DeviceKey(pad, ControlKind.Button, 1);
        var note = new DeviceKey(piano, ControlKind.Note, 60, 0);
        var drum = note with { Channel = 9 };
        var pedal = note with { Kind = ControlKind.Controller, Number = 64 };
        var left = new DeviceKey(pad, ControlKind.Negative, 0);
        var right = left with { Kind = ControlKind.Positive };
        foreach (var key in new[] { a, note, drum, pedal, left, right })
            if (!DeviceKey.TryParse(key.Token, out var parsed) || parsed != key)
                throw new Exception("Controller token did not round trip");
        foreach (string invalid in new[] { "?", "B02:0:id", "B0:1:id", "C123:1:id", "N127:16:id", "N128:0:id", "+0:0:" })
            if (DeviceKey.TryParse(invalid, out _)) throw new Exception("Invalid controller token accepted");

        input.Button(pad, 1, true, 1);
        input.Button(pad, 1, true, 2);
        input.Midi(piano, 0x90, 60, 1, 3);
        input.Midi(piano, 0x99, 60, 127, 4);
        input.Midi(piano, 0xb0, 64, 64, 5);
        input.Midi(piano, 0xb0, 64, 52, 6);
        input.Midi(piano, 0xb0, 121, 0, 7);
        input.Midi(piano, 0xb9, 123, 0, 8);
        input.Midi(piano, 0x89, 60, 88, 9);
        input.Axis(pad, 0, -.62f, 10);
        input.Axis(pad, 0, -.38f, 11);
        input.Axis(pad, 0, .99f, 12);
        input.Release(piano, true, 13);
        input.Button(pad, 1, false, 14);
        input.Release(pad, false, 15);
        input.Axis(pad, 0, .02f, 16);
        input.Midi(piano, 0x90, 60, 12, 17);
        input.Midi(piano, 0x80, 60, 40, 18);
        input.Midi(piano, 0x90, 60, 91, 19);
        input.Midi(piano, 0x90, 60, 0, 20);
        if (!edges.SequenceEqual(new (DeviceKey, bool, long)[] {
            (a,true,1), (note,true,3), (drum,true,4), (pedal,true,5), (pedal,false,7),
            (drum,false,8), (left,true,10), (left,false,12), (right,true,12),
            (note,false,13), (a,false,14), (right,false,15),
            (note,true,17), (note,false,18), (note,true,19), (note,false,20)
        })) throw new Exception("Unexpected HID, MIDI or disconnect edges");
        Console.WriteLine("Controller identity, axis reversal, MIDI channel resets and disconnects passed");
    }
}
