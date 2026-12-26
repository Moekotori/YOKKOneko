using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

public partial class ProfileBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Godot.Collections.Dictionary data, string message);
    private readonly CancellationTokenSource lifetime = new();

    public async void ReadProfile(int algorithm = 0)
    {
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        var token = lifetime.Token;
        try
        {
            var (stats, warning) = await Task.Run(() =>
            {
                var history = new SongHistory(directory, token);
                return (PlayerStats.Read(history.All, (StarAlgorithm)algorithm), history.Error);
            }, token);
            if (token.IsCancellationRequested) return;
            EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary
            {
                ["plays"] = stats.Plays, ["points"] = stats.Points, ["time_ms"] = stats.TimeMs,
                ["combo"] = stats.Combo, ["accuracy"] = stats.Accuracy * 100, ["recent"] = stats.Recent,
                ["four"] = stats.FourTrend, ["seven"] = stats.SevenTrend,
                ["star_system"] = ((StarAlgorithm)algorithm).ToString(),
                ["four_count"] = stats.FourKeys, ["seven_count"] = stats.SevenKeys
            }, warning ?? "");
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary(), ex.Message);
        }
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
