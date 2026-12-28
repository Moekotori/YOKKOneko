using Microsoft.Data.Sqlite;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

// Event starts reserve a seat and an attempt. Only a verified result for the
// same user, edition and chart can consume that entry, even after a restart.
internal sealed class Events
{
    private readonly ScoreDatabase database;
    private readonly ChartReferee referee;
    private readonly TimeProvider clock;
    private readonly Dictionary<int, string[]> eligible;
    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    private const int Day = 86400;

    public Events(ScoreDatabase database, ChartReferee referee, TimeProvider clock)
    {
        this.database = database;
        this.referee = referee;
        this.clock = clock;
        eligible = new[] { 4, 7 }.ToDictionary(k => k, referee.EventCharts);
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS events (
                id TEXT PRIMARY KEY, title TEXT, host TEXT, ends INTEGER, seats INTEGER, tries INTEGER, daily INTEGER);
            CREATE INDEX IF NOT EXISTS event_end ON events(ends);
            CREATE TABLE IF NOT EXISTS event_songs (
                event TEXT, chart TEXT, slot INTEGER, PRIMARY KEY(event, chart));
            CREATE TABLE IF NOT EXISTS event_entries (
                id TEXT PRIMARY KEY, event TEXT, player TEXT, chart TEXT, points INTEGER);
            CREATE INDEX IF NOT EXISTS event_counts ON event_entries(event,player,chart);
            CREATE INDEX IF NOT EXISTS event_player ON event_entries(player,event);
            """;
        cmd.ExecuteNonQuery();
    }

    public EventPage Handle(string player, EventRequest request, CancellationToken token)
    {
        Standing? result = null;
        if (request.Action == "submit")
        {
            var play = request.Play ?? throw new Rejected("trace");
            var song = referee.Resolve(play.Rules);
            if (song.BoardKey != referee.Resolve(EventPage.Rules(request.Chart)).BoardKey)
                throw new Rejected("mismatch", 409);
            result = ChartReferee.Verify(player, song, play.Inputs, token);
        }
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        long now = Now, day = now / Day;
        SqliteCommand Query(string sql, params object[] values)
        {
            var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$" + i, values[i]);
            return cmd;
        }
        long Number(string sql, params object[] values)
        {
            using var cmd = Query(sql, values);
            return (long)cmd.ExecuteScalar()!;
        }
        int Write(string sql, params object[] values)
        {
            using var cmd = Query(sql, values);
            return cmd.ExecuteNonQuery();
        }
        void Add(string id, string name, string owner, long until, int seats, int tries, long daily, string[] charts)
        {
            if (Write("INSERT OR IGNORE INTO events VALUES($0,$1,$2,$3,$4,$5,$6)",
                id, name, owner, until, seats, tries, daily) == 0) return;
            for (int i = 0; i < charts.Length; ++i)
                Write("INSERT INTO event_songs VALUES($0,$1,$2)", id, charts[i], i);
        }

        string key = request.Id;
        if (request.Action == "list")
        {
            foreach (var (keys, pool) in eligible)
                if (pool.Length > 0)
                    Add($"D{day}-{keys}", $"{keys}K", "", (day + 1) * Day, 0, 0, day, [pool[day % pool.Length]]);
            key = "";
        }
        else if (request.Action == "create")
        {
            if (request.Title?.Trim() is not { Length: > 0 and <= 48 } title || title.Any(char.IsControl) ||
                request.Charts is not { Length: >= 1 and <= 16 } list || list.Distinct().Count() != list.Length ||
                request.Hours is < 1 or > 168 || request.Players is < 2 or > 128 || request.Attempts is < 1 or > 50)
                throw new Rejected("rules");
            if (Number("SELECT COUNT(*) FROM events WHERE host=$0 AND ends>$1", player, now) >= 5)
                throw new Rejected("busy", 409);
            foreach (string id in list)
                if (referee.Resolve(EventPage.Rules(id)).Chart is not { Keys: 4 or 7, Bms.Manual: false })
                    throw new Rejected("rules");
            key = Guid.NewGuid().ToString("N");
            Add(key, title, player, now + request.Hours * 3600L, request.Players, request.Attempts, -1, list);
        }
        else if (request.Action is not ("read" or "start" or "submit") || string.IsNullOrEmpty(key))
            throw new Rejected("rules");

        List<EventInfo> events = [];
        using (var cmd = Query("""
            SELECT id,title,host,ends,seats,tries,(SELECT COUNT(*) FROM event_songs WHERE event=events.id)
            FROM events WHERE ($0='' AND ends>$1) OR id=$0 ORDER BY daily DESC, ends DESC LIMIT 60
            """, key, now))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) events.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetInt64(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
        int streak = 0;
        using (var cmd = Query("""
            SELECT DISTINCT daily FROM event_entries JOIN events ON event=events.id
            WHERE player=$0 AND points IS NOT NULL AND daily>=0 ORDER BY daily DESC
            """, player))
        using (var reader = cmd.ExecuteReader())
        {
            long expected = day;
            while (reader.Read())
            {
                long date = reader.GetInt64(0);
                if (streak == 0 && date == day - 1) expected--;
                if (date != expected--) break;
                streak++;
            }
        }
        if (key == "") { tx.Commit(); return new(events.ToArray(), [], [], streak); }
        if (events.Count == 0) throw new Rejected("locked", 409);
        var info = events[0];
        string entry = "";
        if (request.Action is "start" or "submit")
        {
            if (now >= info.Ends || string.IsNullOrEmpty(request.Chart) ||
                Number("SELECT COUNT(*) FROM event_songs WHERE event=$0 AND chart=$1", key, request.Chart) != 1)
                throw new Rejected("locked", 409);
            if (result == null)
            {
                if (info.Players > 0 && Number("SELECT COUNT(*) FROM event_entries WHERE event=$0 AND player=$1", key, player) == 0 &&
                    Number("SELECT COUNT(DISTINCT player) FROM event_entries WHERE event=$0", key) >= info.Players)
                    throw new Rejected("full", 409);
                if (info.Attempts > 0 && Number("SELECT COUNT(*) FROM event_entries WHERE event=$0 AND player=$1 AND chart=$2",
                    key, player, request.Chart) >= info.Attempts) throw new Rejected("attempts", 409);
                entry = Guid.NewGuid().ToString("N");
                Write("INSERT INTO event_entries VALUES($0,$1,$2,$3,NULL)", entry, key, player, request.Chart);
            }
            else if (Write("UPDATE event_entries SET points=$0 WHERE id=$1 AND event=$2 AND chart=$3 AND player=$4 AND points IS NULL",
                result.Score, request.Entry ?? "", key, request.Chart, player) != 1) throw new Rejected("locked", 409);
        }
        List<EventSong> songs = [];
        using (var cmd = Query("""
            SELECT s.chart,COUNT(e.id),COALESCE(MAX(e.points),-1) FROM event_songs s LEFT JOIN event_entries e
            ON e.event=s.event AND e.chart=s.chart AND e.player=$1 WHERE s.event=$0 GROUP BY s.chart ORDER BY s.slot
            """, key, player))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                string id = reader.GetString(0);
                songs.Add(new(id, referee.Resolve(EventPage.Rules(id)).Title, reader.GetInt32(1), reader.GetInt32(2)));
            }
        List<EventRank> ranks = [];
        using (var cmd = Query("""
            SELECT player,SUM(best),COUNT(*) FROM (SELECT player,chart,MAX(points) best FROM event_entries
            WHERE event=$0 AND points IS NOT NULL GROUP BY player,chart)
            GROUP BY player ORDER BY SUM(best) DESC,COUNT(*) DESC,player LIMIT 100
            """, key))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) ranks.Add(new(reader.GetString(0), reader.GetInt64(1), reader.GetInt32(2)));
        tx.Commit();
        return new(events.ToArray(), songs.ToArray(), ranks.ToArray(), streak, entry);
    }
}
