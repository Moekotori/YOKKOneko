using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace YokkoNeko.Bridge;

// Only background readers wait. Request and reply are marshalled through the
// owning window, including cancellation when another scan replaces this one.
public partial class ArchivePrompt : Node
{
    [Signal] public delegate void RequestedEventHandler(string file, bool retry);
    [Signal] public delegate void DismissedEventHandler();

    private readonly SemaphoreSlim serial = new(1);
    private readonly CancellationTokenSource lifetime = new();
    private IProgress<Action> main = null!;
    private TaskCompletionSource<string?>? pending;
    private SongCatalog? source;

    public void Bind(SongCatalog catalog)
    {
        main = new Progress<Action>(action => action());
        source = catalog;
        catalog.AskPassword = Ask;
    }

    private string? Ask(string file, bool retry, CancellationToken token)
    {
        using var job = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime.Token);
        var stop = job.Token;
        serial.Wait(stop);
        var question = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            main.Report(() =>
            {
                if (stop.IsCancellationRequested || source == null || !IsInsideTree())
                {
                    question.TrySetResult(null);
                    return;
                }
                pending = question;
                EmitSignal(SignalName.Requested, file, retry);
            });
            return question.Task.WaitAsync(stop).GetAwaiter().GetResult();
        }
        finally
        {
            main.Report(() =>
            {
                if (pending != question) return;
                pending = null;
                if (source != null) EmitSignal(SignalName.Dismissed);
            });
            serial.Release();
        }
    }

    public void Answer(string password)
    {
        var question = pending;
        pending = null;
        question?.TrySetResult(password.Length == 0 ? null : password);
    }

    public override void _ExitTree()
    {
        if (source != null) source.AskPassword = null;
        source = null;
        lifetime.Cancel();
        Answer("");
    }
}
