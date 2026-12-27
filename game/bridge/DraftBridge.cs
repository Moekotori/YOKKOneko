using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Editing;
using YokkoNeko.Library;
using YokkoNeko.Library.Editing;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Bridge;

public partial class DraftBridge : Node
{
    [Signal] public delegate void CompletedEventHandler(string action, string value, string error);
    private DraftProject? project;
    private PreviewSession? preview;
    private AudioEngineStartRequest output = null!;
    private MixTrack? mix;
    private readonly CancellationTokenSource lifetime = new();
    private string directory = "";
    private Task<string>? pending;
    private string command = "";
    private bool ownsOutput;
    private readonly object saveGate = new();
    private long nextRevision, persisted;

    public override void _Ready()
    {
        SetProcess(false);
        directory = ProjectSettings.GlobalizePath("user://drafts");
    }

    public void Bind(AudioBridge audio, int mode, string device, int hz, int frames)
    {
        preview = new(audio.Session);
        mix = audio.MixTrack;
        output = new("", (AudioBackendKind)mode, device, hz, frames);
    }

    public bool Busy() => pending != null;
    public bool Loaded() => !Busy() && project != null;

    public void LoadMusic(string path, int keys, double bpm, string title)
    {
        Submit("open", token =>
        {
            token.ThrowIfCancellationRequested();
            var next = DraftProject.New(directory, path, keys, bpm,
                title.Length == 0 ? Path.GetFileNameWithoutExtension(path) : title);
            project?.Dispose();
            project = next;
            return next.Restored ? "restored" : "new";
        });
    }

    public void LoadChart(SongCatalog catalog, int index) => Edit(catalog.Selected(index));

    public void LoadHomeChart(HomeMusic music) => Edit(music.Current!);

    private void Edit(IndexedChart chart)
    {
        Submit("open", token =>
        {
            var next = DraftProject.Edit(directory, chart, token, mix);
            project?.Dispose();
            project = next;
            return next.Restored ? "restored" : "import";
        });
    }

    public Godot.Collections.Dictionary Page()
    {
        var draft = project!.Draft;
        var page = draft.Page();
        int[] notes = new int[page.Notes.Length * 3];
        int at = 0;
        foreach (var note in page.Notes)
        {
            notes[at++] = note.Lane;
            notes[at++] = note.Start;
            notes[at++] = note.End;
        }
        return new()
        {
            ["keys"] = draft.Keys, ["title"] = draft.Title, ["artist"] = draft.Artist, ["version"] = draft.Name,
            ["bpm"] = draft.Bpm, ["offset"] = draft.Offset, ["snap"] = draft.Snap, ["bar"] = draft.Measure,
            ["from"] = page.From, ["to"] = page.To, ["rows"] = page.Rows, ["notes"] = notes,
            ["count"] = draft.Count, ["undo"] = draft.CanUndo, ["redo"] = draft.CanRedo, ["limit"] = draft.MaxMeasure
        };
    }

    public void Configure(string title, string artist, string name, double bpm, int offset, int snap, int bar) =>
        project!.Draft.Configure(title, artist, name, bpm, offset, snap, bar);
    public bool Place(int lane, int start, int end, bool erase) => project!.Draft.Edit(lane, start, end, erase);
    public void Undo() => project!.Draft.Undo();
    public void Redo() => project!.Draft.Redo();

    public void SaveDraft(string folder)
    {
        var active = project!;
        var data = active.Draft.Capture();
        var revision = ++nextRevision;
        Submit(folder.Length == 0 ? "save" : "export", token =>
        {
            Persist(active, data, revision);
            return folder.Length == 0 ? "" : active.Export(folder, data, token);
        });
    }

    private void Persist(DraftProject active, DraftData snapshot, long revision)
    {
        lock (saveGate)
        {
            if (revision <= persisted) return;
            active.Save(snapshot);
            persisted = revision;
        }
    }

    // The OS can suspend us before another frame. Serialize only the draft write,
    // never wait for the export's potentially large audio copy.
    public void Checkpoint()
    {
        if ((pending != null && command is ("open" or "close")) || project == null) return;
        try { Persist(project, project.Draft.Capture(), ++nextRevision); }
        catch (Exception error) { IssueLog.Warn(error); }
    }

    public void Listen()
    {
        if (preview == null || project == null || Busy()) return;
        var request = output with { AudioPath = project.AudioPath, VirtualDurationMs = project.VirtualDurationMs,
            StartMilliseconds = Math.Max(0, project.Draft.Start) };
        ownsOutput = true;
        preview.Start(_ => (request, new TrackFiles()));
    }

    public double Playhead() => !ownsOutput || preview == null || preview.Busy || preview.Failure != null
        || preview.Position >= preview.Duration ? -1 : preview.Position;
    public string PlaybackError() => AudioOutputMessage.Error(preview?.Failure);
    public bool Starting() => preview?.Busy == true;
    public void StopListening()
    {
        if (ownsOutput && preview != null) _ = preview.StopAsync();
        ownsOutput = false;
    }

    public void CloseProject()
    {
        Submit("close", _ =>
        {
            project?.Dispose();
            project = null;
            return "";
        });
    }

    private void Submit(string action, Func<CancellationToken, string> run)
    {
        if (pending != null) throw new InvalidOperationException("edit.file_busy");
        command = action;
        if (action is "open" or "close") ownsOutput = false;
        var wait = action is "open" or "close" ? preview?.StopAsync() : null;
        var token = lifetime.Token;
        pending = Task.Run(async () =>
        {
            if (wait != null) await wait.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return run(token);
        }, token);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (pending is not { IsCompleted: true } done) return;
        SetProcess(false);
        pending = null;
        EmitSignal(SignalName.Completed, command, done.IsCompletedSuccessfully ? done.Result : "",
            done.Exception is { } error ? Runtime.FailureReason.Describe(error) : "");
    }

    public override void _ExitTree()
    {
        if (command != "save") lifetime.Cancel();
        try { pending?.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { IssueLog.Warn(e); }
        try { preview?.StopAsync().GetAwaiter().GetResult(); }
        finally { project?.Dispose(); lifetime.Dispose(); }
    }
}
