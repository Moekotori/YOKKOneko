using System.Runtime.InteropServices;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

// Malody 4.x Key (.mr), following the legacy YOKKO MalodyReplayIO layout.
internal static class MalodyReplay
{
    public static ReplayRecording Read(BinaryReader reader, CancellationToken token)
    {
        void Marker(string expected)
        {
            if (Text(reader, true) != expected) throw new InvalidDataException("issue.malody.replay");
            reader.ReadInt32(); // schema / payload version
        }
        Marker("mr format head");
        string hash = Md5(Text(reader, true));
        string difficulty = Text(reader, true), title = Text(reader, true);
        Text(reader, true); // artist
        var summary = new ReplaySummary(reader.ReadInt32(), reader.ReadInt32(), title, difficulty);
        reader.BaseStream.Position += 5 * sizeof(int);
        int flags = reader.ReadInt32(), judge = reader.ReadInt32();
        if ((flags & 2) != 0) throw new InvalidDataException("issue.malody.random");
        var mods = new List<ManiaModId>();
        if ((flags & 4) != 0) mods.Add(ManiaModId.Mirror);
        if ((flags & 8) != 0) mods.Add(ManiaModId.ConstantSpeed);
        if ((flags & 64) != 0) mods.Add(ManiaModId.Hidden);
        double rate = (flags & 0x130) switch
        {
            0 => 1, 16 => 1.2, 32 => 1.5, 256 => .8, _ => throw new InvalidDataException("issue.malody.speed")
        };
        Marker("mr data");
        int count = reader.ReadInt32();
        reader.ReadByte(); // platform
        int played = reader.ReadInt32();
        reader.ReadInt32(); // reserved
        if (count is <= 0 or > MaxEvents || count * 6 > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("issue.malody.count");
        var events = new List<PlayInput>(count);
        bool ordered = true;
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            int time = reader.ReadInt32(), action = reader.ReadByte(), lane = reader.ReadByte();
            if (action is not (1 or 2)) throw new InvalidDataException("issue.malody.input");
            if (time < 0) continue;
            if (events.Count > 0 && (time < events[^1].TimeMs ||
                time == events[^1].TimeMs && events[^1].Down && action == 2)) ordered = false;
            events.Add(new(time, lane, action == 1));
        }
        // A lift at a re-articulation belongs to the old press.
        // Preserve the file order between simultaneous presses on different lanes.
        var replay = new PlayReplay(ChartFormat.Malody, hash, "", null, new(JudgeStyle.MalodyPc, judge),
            WithRate(mods, rate), ordered ? CollectionsMarshal.AsSpan(events)
                : events.OrderBy(e => e.TimeMs).ThenBy(e => e.Down).ToArray()) { PlayedAt = played };
        return ReplayRecording.Direct(ReplaySource.Malody, replay, summary);
    }
}
