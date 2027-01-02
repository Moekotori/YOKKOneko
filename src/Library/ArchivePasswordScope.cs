namespace YokkoNeko.Library;

// Inherit only the requesting catalog's callback on its scan workers. No global
// UI, saved passwords, or prompts from independent scans (e.g. online downloads).
public sealed class ArchivePasswordScope : IDisposable
{
    public delegate string? Prompt(string name, bool retry, CancellationToken token);
    private static readonly AsyncLocal<Prompt?> Active = new();
    private readonly Prompt? previous = Active.Value;

    public ArchivePasswordScope(Prompt? prompt) => Active.Value = prompt;
    public void Dispose() => Active.Value = previous;

    internal static string Ask(string name, bool retry, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Active.Value is not { } prompt) throw new InvalidDataException("issue.archive.encrypted");
        return prompt(name, retry, token) ?? throw new InvalidDataException("issue.archive.skipped");
    }
}
