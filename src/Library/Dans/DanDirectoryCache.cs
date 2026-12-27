using System.Runtime.CompilerServices;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Dans;

// IndexedChart[] is the identity of the immutable library snapshot. A refresh
// or a parked library can release the old snapshot along with its directory.
// Only the latest judge choice is cached. Scores always come from live history.
public sealed class DanDirectoryCache
{
    private sealed record Cached(JudgeStyle Style, bool Mobile, DanDirectory Directory);
    private readonly ConditionalWeakTable<IndexedChart[], Cached> completed = new();

    public Task<DanDirectory> OpenAsync(IndexedChart[] charts, JudgeStyle style, bool mobile, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (completed.TryGetValue(charts, out var hit) && hit.Style == style && hit.Mobile == mobile)
            return Task.FromResult(hit.Directory);
        return Task.Run(() =>
        {
            var directory = new DanDirectory(charts, style, token, mobile);
            token.ThrowIfCancellationRequested();
            completed.AddOrUpdate(charts, new(style, mobile, directory));
            return directory;
        }, token);
    }
}
