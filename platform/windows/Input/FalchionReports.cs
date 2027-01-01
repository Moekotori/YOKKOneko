using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// Wired M705, Gear Link 1.00.25. The only output reports permitted here
// are configuration queries (0x25) and the temporary travel subscription.
// Windows includes the report ID byte even on the unnumbered control pipe.
internal sealed class FalchionReports(Stream control)
{
    private readonly byte[] request = new byte[65], response = new byte[65];
    private enum Query : byte { Master = 0, Actuation = 4, PerKey = 6, Global = 34, Keys = 35, Travel = 97 }

    private async Task QueryAsync(Query query, CancellationToken stop, int position = 0, int page = 0)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(400);
        request[1] = query == Query.Travel ? (byte)0x51 : (byte)0x25;
        request[2] = (byte)query;
        request[4] = checked((byte)page);
        request[5] = checked((byte)position);
        await control.WriteAsync(request, timeout.Token).ConfigureAwait(false);
        int size = await control.ReadAsync(response, timeout.Token).ConfigureAwait(false);
        if (size != response.Length || response[0] != 0 || response[1] != request[1] || response[2] != request[2])
            throw new InvalidDataException("issue.device.response");
    }

    private int Word(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(offset));
    private bool Flag(int offset) => response[offset] switch
    {
        0 => false, 1 => true, _ => throw new InvalidDataException("issue.device.flag")
    };

    public async Task SubscribeAsync(int position, CancellationToken stop)
    {
        if (position <= 0) throw new ArgumentOutOfRangeException(nameof(position), "issue.device.position");
        await QueryAsync(Query.Travel, stop, position).ConfigureAwait(false);
        if (Word(5) != position) throw new InvalidDataException("issue.device.travel");
    }

    public async Task<KeyTravelSettings> ReadAsync(int[] positions, CancellationToken stop)
    {
        await QueryAsync(Query.Master, stop).ConfigureAwait(false);
        bool master = Flag(5);
        await QueryAsync(Query.Global, stop).ConfigureAwait(false);
        int pages = response[5], count = Word(6);
        bool continuous = Flag(12), groupEnabled = Flag(13);
        int press = Word(8), release = Word(3) == 1 ? Word(10) : press;
        if (count > 128 || pages != (count + 7) / 8 || press > 250 || release > 250)
            throw new InvalidDataException("issue.device.layout");
        var grouped = new bool[256];
        for (int i = 0; i < pages; i++)
        {
            await QueryAsync(Query.Keys, stop, page: i).ConfigureAwait(false);
            int length = Math.Min(8, count - i * 8);
            for (int j = 0; j < length; j++)
            {
                int key = Word(5 + j * 2);
                if (key < grouped.Length) grouped[key] = true;
            }
        }
        var settings = new SwitchSettings[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            int key = positions[i];
            if (key == 0) { settings[i] = new(-1, -1, -1); continue; }
            await QueryAsync(Query.Actuation, stop, key).ConfigureAwait(false);
            int ap = Word(5);
            int down = groupEnabled ? press : 0, up = groupEnabled ? release : 0;
            if (!grouped[key])
            {
                await QueryAsync(Query.PerKey, stop, key).ConfigureAwait(false);
                bool enabled = Flag(10);
                down = enabled ? Word(5) : 0;
                up = enabled && Word(3) == 1 ? Word(7) : down;
            }
            settings[i] = new(ap is >= 10 and <= 350 ? ap : -1, down <= 250 ? down : -1, up <= 250 ? up : -1);
        }
        return new(master, continuous, settings);
    }

    internal static bool TryDepth(ReadOnlySpan<byte> report, int position, out int depth)
    {
        depth = -1;
        if (report.Length != 21 || report[0] != 3 || report[1] != 0x7e || position <= 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(report[2..]) != position) return false;
        int value = BinaryPrimitives.ReadUInt16LittleEndian(report[4..]);
        if (value > 350) return false;
        depth = value;
        return true;
    }
}
