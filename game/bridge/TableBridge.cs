using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library;
using YokkoNeko.Library.Tables;

namespace YokkoNeko.Bridge;

public partial class TableBridge : Node
{
    [Signal] public delegate void ReadyTableEventHandler(Dictionary info, string error);
    internal TableStore? Store { get; set; }
    private CancellationTokenSource? pending;
    private TableMatches? table;
    private IndexedChart[]? snapshot;

    public async void OpenTable(SongCatalog catalog, int source, string file, bool refresh)
    {
        CloseTable();
        using var job = pending = new CancellationTokenSource();
        var token = job.Token;
        var charts = catalog.Charts;
        string path = file == "" ? "" : ProjectSettings.GlobalizePath(file);
        try
        {
            var result = await Task.Run(() => Store!.Open(source, path, refresh, charts, token), token);
            if (token.IsCancellationRequested) return;
            table = result;
            snapshot = charts;
            string[] names = System.Array.ConvertAll(table.Levels, level =>
                $"{level.Name}   ·   {level.Songs.Length - level.Missing.Length}/{level.Songs.Length}");
            EmitSignal(SignalName.ReadyTable, new Dictionary
            {
                ["name"] = table.Name, ["total"] = table.Total, ["missing"] = table.Missing, ["levels"] = names
            }, "");
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            bool noCache = source == 0 && file == "" &&
                ex is System.IO.FileNotFoundException or System.IO.DirectoryNotFoundException;
            string reason = noCache ? "tables.none" : Runtime.FailureReason.Describe(ex);
            if (source != 0) reason = Core.Issue.With("issue.join", "tables.unavailable", reason);
            else if (reason == "issue.system.data") reason = "tables.invalid";
            EmitSignal(SignalName.ReadyTable, new Dictionary(), reason);
        }
        finally { if (pending == job) pending = null; }
    }

    public Dictionary ReadPage(int level, bool missing, int start, int limit)
    {
        if (table == null || (uint)level >= table.Levels.Length) return new();
        var group = table.Levels[level];
        var songs = missing ? group.Missing : group.Songs;
        Array<Dictionary> rows = [];
        int first = Math.Clamp(start, 0, songs.Length);
        for (int i = first; i < Math.Min(songs.Length, first + Math.Clamp(limit, 1, 20)); i++)
        {
            var row = songs[i];
            rows.Add(new() { ["title"] = row.Song.Title, ["artist"] = row.Song.Artist, ["index"] = row.Index });
        }
        return new() { ["size"] = songs.Length, ["total"] = group.Songs.Length, ["missing"] = group.Missing.Length, ["rows"] = rows };
    }

    public bool IsCurrent(SongCatalog catalog) => snapshot != null && snapshot == catalog.Charts;

    public void CloseTable()
    {
        pending?.Cancel();
        pending = null;
        snapshot = null;
        table = null;
    }

    public override void _ExitTree() => CloseTable();
}
