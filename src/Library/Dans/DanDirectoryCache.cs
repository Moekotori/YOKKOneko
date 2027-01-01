using System.Runtime.CompilerServices;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Tables;

namespace YokkoNeko.Library.Dans;

// IndexedChart[] is the identity of the immutable library snapshot. A refresh
// or a parked library can release the old snapshot along with its directory.
// Only the latest judge choice is cached. Scores always come from live history.
public sealed class DanDirectoryCache
{
    private sealed record Cached(JudgeStyle Style, bool Mobile, string? Path, long Revision, DanDirectory Directory)
    {
        public readonly Lazy<HashSet<int>> Members = new(() =>
            Directory.Entries.SelectMany(entry => entry.Tracks).Select(track => track.Index).ToHashSet());
    }
    private readonly ConditionalWeakTable<IndexedChart[], Cached> completed = new();

    public Task<DanDirectory> OpenAsync(IndexedChart[] charts, JudgeStyle style, bool mobile, CancellationToken token,
        string? tables = null, string? cacheDirectory = null)
    {
        token.ThrowIfCancellationRequested();
        return Task.Run(() => Open(charts, style, mobile, token, tables, cacheDirectory).Directory, token);
    }

    // Search already runs on a worker. The scoring preset does not affect membership.
    internal IReadOnlySet<int> Members(IndexedChart[] charts, string? root, CancellationToken token) =>
        Open(charts, null, false, token, root == null ? null : Path.Combine(root, "tables"),
            root == null ? null : Path.Combine(root, "index")).Members.Value;

    private Cached Open(IndexedChart[] charts, JudgeStyle? style, bool mobile, CancellationToken token,
        string? tables, string? cacheDirectory)
    {
        token.ThrowIfCancellationRequested();
        string? path = tables == null ? null : TableStore.LocalPath(tables);
        long revision = path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
        if (completed.TryGetValue(charts, out var hit) && hit.Path == path && hit.Revision == revision &&
            (style == null || hit.Style == style && hit.Mobile == mobile)) return hit;
        var local = revision == 0 ? [] : TableStore.LocalCourses(path!, token);
        var analysis = cacheDirectory != null && charts.Length is > 0 and <= 200000
            ? new DanAnalysisCache(cacheDirectory, charts, token) : null;
        var preference = style ?? JudgeStyle.OsuStable;
        var directory = new DanDirectory(charts, preference, token, mobile, local, analysis);
        token.ThrowIfCancellationRequested();
        analysis?.Save(token);
        token.ThrowIfCancellationRequested();
        var result = new Cached(preference, mobile, path, revision, directory);
        completed.AddOrUpdate(charts, result);
        return result;
    }
}
