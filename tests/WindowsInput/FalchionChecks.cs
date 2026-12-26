using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Input;

internal static class FalchionChecks
{
    public static async Task Device()
    {
        using var monitor = new FalchionMonitor(['D', 'F', 'J', 'K'], 0);
        for (int i = 0; i < 70 && !monitor.Failed && monitor.Settings == null; i++) await Task.Delay(20);
        if (monitor.Settings is not { } config) throw new Exception("M705 not responding");
        Console.WriteLine($"RT master={config.Master} continuous={config.Continuous}");
        for (int i = 0; i < config.Keys.Count; i++) Console.WriteLine($"{"DFJK"[i]} {config.Keys[i]}");
        await Task.Delay(250);
        if (monitor.Failed) throw new Exception("Travel notification unavailable");
        Console.WriteLine($"D key peak (hundredths of a mm, -1 if idle) {monitor.Sample.Peak}");
    }

    public static async Task Run()
    {
        int[] codes = Array.ConvertAll(new[] { 'D', 'F', 'J', 'K', ' ' }, key => FalchionKeys.Position(key));
        if (!codes.SequenceEqual(new[] { 33, 34, 37, 38, 61 })) throw new Exception("M705 switch mapping");
        var packet = new byte[21];
        packet[0] = 3; packet[1] = 0x7e; packet[2] = 33; packet[4] = 94; packet[5] = 1;
        if (!FalchionReports.TryDepth(packet, 33, out int depth) || depth != 350 ||
            FalchionReports.TryDepth(packet, 34, out _) || FalchionReports.TryDepth(packet.AsSpan(0, 6), 33, out _))
            throw new Exception("Travel event filter");
        packet[4]++;
        if (FalchionReports.TryDepth(packet, 33, out _)) throw new Exception("Travel out of range");
        packet[4] = packet[5] = 0;
        if (!FalchionReports.TryDepth(packet, 33, out depth) || depth != 0) throw new Exception("Travel at rest");
        var reports = new FalchionReports(new Replies());
        var values = await reports.ReadAsync([33, 34, 37, 0], default);
        if (!values.Master || values.Continuous || values.Keys[0] != new SwitchSettings(120, 110, 110) ||
            values.Keys[1] != new SwitchSettings(120, 0, 0) ||
            values.Keys[2] != new SwitchSettings(120, 15, 20) || values.Keys[3].Actuation != -1)
            throw new Exception("Global, individual and unassigned RT settings");
        await reports.SubscribeAsync(33, default);
    }

    private sealed class Replies : MemoryStream
    {
        private byte[] reply = [];
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken token)
        {
            var data = bytes.Span;
            if (data.Length != 65 || data[0] != 0) throw new Exception("Report size");
            reply = (data[1], data[2]) switch
            {
                (37, 0) => [0, 37, 0, 0, 0, 1],
                (37, 34) => [0, 37, 34, 0, 0, 1, 4, 0, 110, 0, 110, 0, 0, 1],
                (37, 35) => [0, 37, 35, 4, 0, 31, 0, 32, 0, 33, 0, 18, 0],
                (37, 4) => [0, 37, 4, 0, 0, 120],
                (37, 6) when data[5] == 34 => [0, 37, 6],
                (37, 6) when data[5] == 37 => [0, 37, 6, 1, 0, 15, 0, 20, 0, 0, 1],
                (81, 97) when data[5] == 33 => [0, 81, 97, 0, 0, 33],
                _ => throw new Exception("Unexpected M705 command")
            };
            return ValueTask.CompletedTask;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> bytes, CancellationToken token)
        {
            bytes.Span.Clear();
            reply.CopyTo(bytes);
            return ValueTask.FromResult(bytes.Length);
        }
    }
}
