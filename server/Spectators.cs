using System.Security.Cryptography;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

internal sealed class Spectators(TimeProvider clock)
{
    private readonly Dictionary<string, (LiveReply Snapshot, long Time)> sessions = [];

    public void Stop(string user)
    {
        lock (sessions)
            foreach (var pair in sessions.Where(p => p.Value.Snapshot.Player == user).ToArray())
                sessions.Remove(pair.Key);
    }

    public LiveReply Handle(string user, LiveRequest command)
    {
        lock (sessions)
        {
            long now = clock.GetUtcNow().ToUnixTimeSeconds();
            foreach (var pair in sessions.Where(p => now - p.Value.Time > 60).ToArray()) sessions.Remove(pair.Key);
            if (command.Action == "open")
            {
                Stop(user);
                if (sessions.Count >= 512) throw new Rejected("busy", 409);
                string code;
                do code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)); while (sessions.ContainsKey(code));
                var room = new LiveReply(code, user, "", null, 0);
                sessions[code] = (room, now);
                return room;
            }
            if (command.Code == null || !sessions.TryGetValue(command.Code, out var state))
                throw new Rejected("no_room", 404);
            var snapshot = state.Snapshot;
            if (command.Action == "watch") return snapshot;
            if (snapshot.Player != user) throw new Rejected("locked", 403);
            if (command.Action == "close") { sessions.Remove(command.Code); return snapshot; }
            if (command.Action != "push" || command.Title is not { Length: <= 180 } ||
                command.Frame is { } f && (f.Keys is not (4 or 7) || f.Notes is not { Length: <= 768 } ||
                f.Notes.Length % 3 != 0 || f.Hits is not { Length: <= 512 } || f.Hits.Length % 2 != 0 ||
                f.Rate is < .1 or > 3 || f.Accuracy is < 0 or > 1))
                throw new Rejected("rules");
            var next = snapshot with { Title = command.Title, Frame = command.Frame, Sequence = snapshot.Sequence + 1 };
            sessions[command.Code] = (next, now);
            return next with { Frame = null };
        }
    }
}
