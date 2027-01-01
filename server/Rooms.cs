using System.Security.Cryptography;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

internal sealed class Rooms(TimeProvider clock)
{
    private sealed class Room(string code, Contest song, string owner, long now)
    {
        public string Code => code;
        public Contest Song = song;
        public string AddedBy = owner;
        public Queue<(Contest Song, string Player)> Queue = new();
        public Queue<RoomSong> History = new();
        public string Host = owner;
        public Dictionary<string, Participant> Players = new() { [owner] = new(owner, false, null) };
        public long Last = now;
        public long Start;
        public int Round;
        public Lobby Snapshot(long utc) => new(Code, Host, Song.Title, Song.ChartId, Song.Label,
            Players.Values.ToArray(), Round, Start, utc)
        {
            Queue = Queue.Select(q => new RoomSong(q.Song.ChartId, q.Song.Title, q.Song.Label, q.Player)).ToArray(),
            History = History.ToArray()
        };
    }

    private readonly Dictionary<string, Room> rooms = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Room> membership = new(StringComparer.Ordinal);
    private long Now => clock.GetUtcNow().ToUnixTimeMilliseconds();

    public Lobby? Update(string user, RoomCommand request, Contest? song)
    {
        lock (rooms)
        {
            long now = Now;
            foreach (var old in rooms.Values.Where(r => now - r.Last > 30 * 60 * 1000).ToArray())
            {
                foreach (string name in old.Players.Keys) membership.Remove(name);
                rooms.Remove(old.Code);
            }
            if (request.Action == "leave") { Leave(user); return null; }
            if (request.Action == "create")
            {
                if (song == null || rooms.Count >= 512) throw new Rejected("busy", 409);
                Leave(user);
                string code;
                do { code = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)); } while (rooms.ContainsKey(code));
                var created = new Room(code, song, user, now);
                rooms.Add(code, created);
                membership[user] = created;
                return created.Snapshot(now);
            }
            if (request.Code == null || !rooms.TryGetValue(request.Code.Trim().ToUpperInvariant(), out var room))
                throw new Rejected("no_room", 404);
            if (request.Action == "join" && !room.Players.ContainsKey(user))
            {
                if (room.Song.BoardKey != song?.BoardKey) throw new Rejected("mismatch", 409);
                if (room.Players.Count >= 8 || room.Start != 0) throw new Rejected("locked", 409);
                Leave(user);
                room.Players.Add(user, new(user, false, null));
                membership[user] = room;
            }
            if (!room.Players.TryGetValue(user, out var me)) throw new Rejected("no_room", 404);
            switch (request.Action)
            {
                case "poll" or "join": break;
                case "ready" or "unready":
                    if (room.Start != 0 || room.Song.BoardKey != song?.BoardKey) throw new Rejected("mismatch", 409);
                    room.Players[user] = me with { Ready = request.Action == "ready" };
                    if (room.Players.Count >= 2 && room.Players.Values.All(p => p.Ready))
                    {
                        room.Start = now + 7500;
                        room.Round++;
                    }
                    break;
                case "enqueue" when song != null && room.Queue.Count < 16:
                    room.Queue.Enqueue((song, user));
                    break;
                case "drop" when user == room.Host && room.Queue.Count > 0:
                    room.Queue.Dequeue();
                    break;
                case "next" when user == room.Host && room.Queue.Count > 0:
                case "reset" when user == room.Host && room.Start > 0:
                    if (room.Start > 0 && now < room.Start + 30000 && room.Players.Values.Any(p => p.Result == null))
                        throw new Rejected("locked", 409);
                    if (room.Start > 0)
                    {
                        room.History.Enqueue(new(room.Song.ChartId, room.Song.Title, room.Song.Label, room.AddedBy));
                        if (room.History.Count > 32) room.History.Dequeue();
                    }
                    if (request.Action == "next") (room.Song, room.AddedBy) = room.Queue.Dequeue();
                    room.Start = 0;
                    foreach (string name in room.Players.Keys.ToArray()) room.Players[name] = new(name, false, null);
                    break;
                default: throw new Rejected("locked", 409);
            }
            room.Last = now;
            return room.Snapshot(now);
        }
    }

    public void Finish(string user, Contest song, Submission play, Standing result)
    {
        if (play.Room == "") return;
        lock (rooms)
        {
            if (!membership.TryGetValue(user, out var room) || room.Code != play.Room ||
                room.Round != play.Round || room.Start == 0 || Now < room.Start ||
                room.Song.BoardKey != song.BoardKey || room.Players[user].Result != null)
                throw new Rejected("locked", 409);
            room.Players[user] = new(user, true, result);
            room.Last = Now;
        }
    }

    public void Leave(string user)
    {
        lock (rooms)
        {
            if (!membership.Remove(user, out var room)) return;
            room.Players.Remove(user);
            if (room.Players.Count == 0) rooms.Remove(room.Code);
            else if (room.Host == user) room.Host = room.Players.Keys.First();
        }
    }
}
