using System;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Mods;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class ReplayAction : Node
{
    [Signal] public delegate void FinishedEventHandler(string result, string error);

    public void Save(PlayBridge round) => Complete(round.SaveFailure());

    public void CopyMods(SongCatalog catalog, int index, string file)
    {
        var archive = new ArchiveTransfer(ProjectSettings.GlobalizePath("user://song-select"));
        var metadata = catalog.Selected(index).Metadata;
        Complete(Task.Run(() =>
        {
            var mods = archive.Read(file).Bind(metadata).Mods;
            return ModSelection.Preset(ManiaModConfigurationCodec.Capture(mods));
        }));
    }

    public void Export(string id, bool archived, string format, Node source, int index)
    {
        var chart = source switch
        {
            SongCatalog catalog => catalog.Selected(index),
            PlayBridge round => round.CurrentChart,
            _ => null
        };
        string profile = ProjectSettings.GlobalizePath("user://song-select");
        string folder = System.IO.Path.Combine(OS.GetSystemDir(OS.SystemDir.Documents), "YOKKO", "Replays");
        Complete(Task.Run(() => archived ? new ArchiveTransfer(profile).Export(id, folder, format, chart)
            : new ReplayStore(profile).Export(id, folder, format, chart)));
    }

    private async void Complete(Task<string>? job)
    {
        string result = "", error = "";
        try
        {
            if (job == null) throw new System.IO.InvalidDataException("issue.replay.input");
            result = await job;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { error = Runtime.FailureReason.Describe(e); }
        if (IsInstanceValid(this) && IsInsideTree()) EmitSignal(SignalName.Finished, result, error);
    }
}
