using Microsoft.Data.Sqlite;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

internal sealed class ScoreDatabase
{
    private readonly string connectionString;
    public ScoreDatabase(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connectionString = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS users (
                id TEXT PRIMARY KEY, name TEXT UNIQUE NOT NULL, hash TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS results (
                board TEXT NOT NULL, player TEXT NOT NULL REFERENCES users(id),
                score INTEGER NOT NULL, accuracy REAL NOT NULL, combo INTEGER NOT NULL,
                PRIMARY KEY(board, player)
            );
            CREATE INDEX IF NOT EXISTS ranking ON results(board,score DESC,accuracy DESC,combo DESC);
            """;
        cmd.ExecuteNonQuery();
    }

    internal SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }

    public bool Create(string id, string name, string hash)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO users(id,name,hash) VALUES($id,$name,$hash)";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$hash", hash);
        return cmd.ExecuteNonQuery() == 1;
    }

    public (string Name, string Hash)? Find(string id)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT name,hash FROM users WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), reader.GetString(1)) : null;
    }

    public Standing[] Ranking(string key, Standing? score = null)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.Parameters.AddWithValue("$board", key);
        if (score != null)
        {
            command.CommandText = """
                INSERT INTO results(board,player,score,accuracy,combo) VALUES($board,$player,$score,$accuracy,$combo)
                ON CONFLICT(board,player) DO UPDATE SET score=$score,accuracy=$accuracy,combo=$combo
                WHERE (score,accuracy,combo) < ($score,$accuracy,$combo);
                """;
            command.Parameters.AddWithValue("$player", score.Name.ToUpperInvariant());
            command.Parameters.AddWithValue("$score", score.Score);
            command.Parameters.AddWithValue("$accuracy", score.Accuracy);
            command.Parameters.AddWithValue("$combo", score.Combo);
            command.ExecuteNonQuery();
        }
        command.CommandText = """
            SELECT name,score,accuracy,combo FROM results JOIN users ON users.id=results.player
            WHERE board=$board ORDER BY score DESC,accuracy DESC,combo DESC,name LIMIT 50
            """;
        using var reader = command.ExecuteReader();
        List<Standing> rows = [];
        while (reader.Read()) rows.Add(new(reader.GetString(0), reader.GetInt32(1), reader.GetDouble(2), reader.GetInt32(3)));
        return rows.ToArray();
    }
}
