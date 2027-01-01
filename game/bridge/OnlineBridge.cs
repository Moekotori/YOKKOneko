using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Mods;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Bridge;

// One request at a time. Only immutable files / DTOs cross the worker boundary.
public partial class OnlineBridge : Node
{
    [Signal] public delegate void CompletedEventHandler(string command, Dictionary payload, string problem);
    private OnlineClient? connection;
    private ReplayStore traces = null!;
    private readonly CancellationTokenSource lifetime = new();
    private Task<Board?>? task;
    private string current = "";
    private IndexedChart? selected;
    private MatchRules? setup;
    private string replayId = "";
    private string roomCode = "";
    private int roomRound;
    public bool Busy() => task != null;
    public string Account() => connection?.Player ?? "";
    public string ServiceTag() => connection?.ServiceTag ?? "";
    public int StartDelay() => connection?.StartsIn ?? -1;
    public bool InRoom() => connection?.Room != null;
    public bool CanPost() => replayId.Length != 0;
    public bool HasChart() => setup != null;
    public string Restriction { get; private set; } = "";

    public override void _Ready()
    {
        SetProcess(false);
        traces = new(ProjectSettings.GlobalizePath("user://song-select"));
    }

    public void SelectGame(SongCatalog catalog, int index, ModBridge mods, JudgementBridge rules, string trace = "")
    {
        selected = index >= 0 ? catalog.Selected(index) : null;
        setup = null;
        replayId = "";
        var active = mods.Active;
        Restriction = MatchRules.Restriction(active, mods.IsNsvFor(index)) ?? "";
        if (selected == null || Restriction.Length != 0) return;
        var chart = selected.Metadata;
        var layout = chart.Bms(catalog.AutoScratch);
        int lanes = layout.Automatic ? layout.Lanes : chart.LaneCount;
        string id = SongHistory.Identity(selected);
        var judge = rules.Request.Resolve(YokkoNeko.Core.Play.JudgementSource.From(chart), active)
            .ForChart(catalog.Stars.HasMines(index) != false);
        setup = new(id, ManiaModConfigurationCodec.Capture(active), judge, layout.Automatic);
        string fingerprint = active.Fingerprint;
        var candidates = catalog.History.For(id).Where(s => s.ReplayId != null && s.Keys == lanes);
        var row = trace.Length > 0 ? candidates.FirstOrDefault(s => s.ReplayId == trace) :
            candidates.Where(s => s.Fingerprint == fingerprint && s.Judgement == judge).MaxBy(s => s.Score);
        if (row is { Configuration: not null, Judgement: not null, ReplayId: not null })
        {
            setup = new(id, row.Configuration, row.Judgement, layout.Automatic);
            replayId = row.ReplayId;
        }
    }

    public void Login(string address, string name, string secret, bool register)
    {
        if (Busy()) return;
        connection?.Dispose();
        connection = null;
        try { connection = new(address); }
        catch (OnlineException ex)
        {
            EmitSignal(SignalName.Completed, "login", new Dictionary(), ex.Message);
            return;
        }
        Run("login", async token =>
        {
            await connection.Login(new(name, secret), register, token).ConfigureAwait(false);
            return null;
        });
    }

    public void Logout() => Run("logout", async token =>
    {
        await connection!.Logout(token).ConfigureAwait(false);
        return null;
    });

    public void Board() => Run("board", async token => await connection!.ReadBoard(setup!, token).ConfigureAwait(false));

    public void Room(string action, string code = "")
    {
        var config = setup;
        Run(action, async token =>
        {
            await connection!.UpdateRoom(action, config, token, code.Length == 0 ? null : code).ConfigureAwait(false);
            return null;
        });
    }

    public void MarkStart()
    {
        roomCode = connection?.Room?.Code ?? "";
        roomRound = connection?.Room?.Round ?? 0;
    }

    public void ClearStart() { roomCode = ""; roomRound = 0; }

    public void Share(bool fromRound)
    {
        if (selected is not { } chart || setup is not { } match || !CanPost()) return;
        var id = replayId;
        string code = fromRound && connection?.Room?.Code == roomCode && connection.Room.Round == roomRound ? roomCode : "";
        int number = roomRound;
        Run("submit", async token =>
        {
            string key = SongHistory.Identity(chart);
            int lanes = match.AutoScratch ? chart.Metadata.Bms(true).Lanes : chart.Metadata.LaneCount;
            var replay = traces.Open(id, key, chart.Metadata.Format, lanes).Replay;
            var rules = new MatchRules(key, ManiaModConfigurationCodec.Capture(replay.Mods), replay.Profile, match.AutoScratch);
            return await connection!.Submit(new(rules, replay.Inputs.ToArray(), code, number), token).ConfigureAwait(false);
        });
    }

    private void Run(string command, Func<CancellationToken, Task<Board?>> run)
    {
        if (Busy()) return;
        current = command;
        var token = lifetime.Token;
        task = Task.Run(() => run(token), token);
        SetProcess(true);
    }

    private static Dictionary StandingRow(Standing row) => new()
    {
        ["name"] = row.Name, ["score"] = row.Score, ["accuracy"] = row.Accuracy * 100, ["combo"] = row.Combo
    };

    internal OnlineClient? Client => connection;

    private static Array<Dictionary> QueueRows(RoomSong[] songs)
    {
        Array<Dictionary> rows = [];
        foreach (var song in songs)
            rows.Add(new() { ["chart"] = song.Chart, ["title"] = song.Title, ["rules"] = song.Rules, ["by"] = song.AddedBy });
        return rows;
    }

    public Dictionary RoomState()
    {
        if (connection?.Room is not { } room) return new();
        Array<Dictionary> rows = [];
        foreach (var player in room.Players)
        {
            var entry = player.Result == null ? new Dictionary { ["name"] = player.Name } : StandingRow(player.Result);
            entry["ready"] = player.Ready;
            rows.Add(entry);
        }
        return new()
        {
            ["queue"] = QueueRows(room.Queue), ["history"] = QueueRows(room.History),
            ["code"] = room.Code, ["host"] = room.Host, ["title"] = room.Title, ["rules"] = room.Rules,
            ["round"] = room.Round, ["started"] = room.StartUtc > 0, ["chart"] = room.Chart, ["players"] = rows
        };
    }

    public override void _Process(double delta)
    {
        if (task is not { IsCompleted: true } job) return;
        SetProcess(false);
        task = null;
        Dictionary payload = [];
        var error = job.Exception?.GetBaseException();
        string code = error switch
        {
            OnlineException ex => ex.Message,
            System.IO.IOException or System.IO.InvalidDataException => "trace",
            null => job.IsCanceled ? "connection" : "",
            _ => "connection"
        };
        if (job.IsCompletedSuccessfully && job.Result is { } b)
        {
            Array<Dictionary> rows = [];
            foreach (var row in b.Rows) rows.Add(StandingRow(row));
            payload["rows"] = rows;
            payload["title"] = b.Title;
            payload["rules"] = b.Rules;
        }
        else if (InRoom()) payload = RoomState();
        EmitSignal(SignalName.Completed, current, payload, code);
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        connection?.Dispose();
        lifetime.Dispose();
    }
}
