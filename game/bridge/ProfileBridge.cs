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
    [Signal] public delegate void SkillsLoadedEventHandler(Godot.Collections.Dictionary data, string message);
    private CancellationTokenSource? pending;

    public async void ReadProfile(int algorithm = 0, SongCatalog? catalog = null, SongPreview? preview = null)
    {
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        Cancel();
        using var job = new CancellationTokenSource();
        pending = job;
        var token = job.Token;
        var charts = catalog?.Charts ?? [];
        var calculator = preview?.PatternCalculator;
        var rating = preview?.Ratings;
        var system = ChartDifficulty.Select((StarAlgorithm)algorithm);
        try
        {
            var (stats, history) = await Task.Run(() =>
            {
                var saved = new SongHistory(directory, token);
                return (PlayerStats.Read(saved.All, system), saved);
            }, token);
            if (token.IsCancellationRequested) return;
            var data = new Godot.Collections.Dictionary
            {
                ["plays"] = stats.Plays, ["points"] = stats.Points, ["time_ms"] = stats.TimeMs,
                ["combo"] = stats.Combo, ["accuracy"] = stats.Accuracy * 100, ["recent"] = stats.Recent,
                ["four"] = stats.FourTrend, ["seven"] = stats.SevenTrend,
                ["star_system"] = ChartDifficulty.Name(system),
                ["four_count"] = stats.FourKeys, ["seven_count"] = stats.SevenKeys
            };
            // Existing statistics don't wait for archived charts or a native pattern estimate.
            EmitSignal(SignalName.Loaded, data, history.Error ?? "");
            if (stats.Plays == 0 || token.IsCancellationRequested) return;
            var (four, seven, fourRating, sevenRating) = await Task.Run(() =>
            {
                var classified = PatternHistory.Resolve(history.All, charts, system, calculator, token, rating);
                return (SkillStats.Read(classified, 4, system), SkillStats.Read(classified, 7, system),
                    PlayerRating.Read(classified, 4, rating, token), PlayerRating.Read(classified, 7, rating, token));
            }, token);
            if (token.IsCancellationRequested) return;
            data["skills4"] = Rows(four);
            data["skills7"] = Rows(seven);
            if (fourRating != null) data["rating4"] = Rating(fourRating);
            if (sevenRating != null) data["rating7"] = Rating(sevenRating);
            EmitSignal(SignalName.SkillsLoaded, data, history.Error ?? "");
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                EmitSignal(SignalName.Loaded, new Godot.Collections.Dictionary(), Runtime.FailureReason.Describe(ex));
        }
        finally { if (pending == job) pending = null; }
    }

    private static Godot.Collections.Dictionary Rating(PlayerRating rating)
    {
        Godot.Collections.Array<Godot.Collections.Dictionary> rows = [];
        foreach (var skill in rating.Skills)
            rows.Add(new()
            {
                ["name"] = skill.Name, ["value"] = skill.Rating, ["peak"] = skill.Peak,
                ["title"] = skill.Title, ["accuracy"] = skill.Accuracy * 100
            });
        return new()
        {
            ["overall"] = rating.Overall, ["charts"] = rating.Charts, ["plays"] = rating.Plays, ["rows"] = rows
        };
    }

    private static Godot.Collections.Array<Godot.Collections.Dictionary> Rows(SkillStats[] stats)
    {
        Godot.Collections.Array<Godot.Collections.Dictionary> result = [];
        foreach (var row in stats)
            result.Add(new()
            {
                ["name"] = row.Name, ["plays"] = row.Plays, ["charts"] = row.Charts, ["rating"] = row.Rating,
                ["accuracy"] = row.Accuracy * 100, ["trend"] = row.Trend, ["latest"] = row.LatestTitle,
                ["highlight"] = row.Highlight
            });
        return result;
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public override void _ExitTree() => Cancel();
}
