using System.IO.Compression;
using YokkoNeko.Core;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

// A short-lived, set-relative view of optional assets. Keep the selected inner
// archive open for the entire load, never reopen the ZIP for individual frames.
internal sealed class PlayAssets
{
    private readonly IndexedChart chart;
    private readonly string folder;
    private readonly LazerFiles? lazer;
    private readonly Dictionary<string, ZipArchiveEntry> packed = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];

    public PlayAssets(IndexedChart chart, ZipArchive? archive, CancellationToken token)
    {
        this.chart = chart;
        folder = Path.GetDirectoryName(chart.File.Path)!;
        if (chart.Source == ChartSource.Lazer) lazer = LazerFiles.ForPlay(chart, token);
        if (archive == null) return;
        string prefix = ChartArchive.Folder(LibraryPaths.RelativeName(chart.File.Entry)!);
        foreach (var entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Name.Length > 0 && LibraryPaths.RelativeName(entry.FullName) is { } path &&
                path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                packed.TryAdd(path[prefix.Length..], entry);
        }
    }

    public (ZipArchiveEntry? Member, string? Path) Resolve(string raw)
    {
        if (LibraryPaths.RelativeName(raw) is not { } name) return default;
        if (chart.Source == ChartSource.Local) return (null, LibraryPaths.LocalAsset(folder, name)?.Path);
        return (packed.GetValueOrDefault(name), lazer?.Get(name)?.Path);
    }

    public string? ResolveBga(string raw)
    {
        if (LibraryPaths.RelativeName(raw) is not { } name) return null;
        foreach (string candidate in BgaMedia.Candidates(name))
        {
            try
            {
                var (member, local) = Resolve(candidate);
                if (member is { Length: > 0 } || local != null && new FileInfo(local).Length > 0)
                    return candidate;
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
        return null;
    }

    public ReadOnlyMemory<byte> SharedStoryboard(CancellationToken token)
    {
        if (chart.Metadata.Format != ChartFormat.OsuMania) return default;
        try
        {
            long limit = 48L << 20;
            if (chart.SelectedStoryboard is { } explicitlySelected)
                return Read(explicitlySelected, limit, ref limit, token) ?? [];
            var meta = chart.Metadata;
            string title = string.IsNullOrWhiteSpace(meta.Artist) ? Path.GetFileNameWithoutExtension(meta.AudioName) ?? ""
                : $"{meta.Artist} - {meta.Title}";
            string author = string.IsNullOrWhiteSpace(meta.Creator) ? "" : $" ({meta.Creator})";
            string main = Clean(title + author) + ".osb";
            string alt = Clean(title) + ".osb";
            string? single = null, fallback = null;
            int count = 0;
            IEnumerable<string> names = chart.Source == ChartSource.Local
                ? Directory.EnumerateFiles(folder, "*.osb", new EnumerationOptions
                    { MatchCasing = MatchCasing.CaseInsensitive, AttributesToSkip = FileAttributes.ReparsePoint })
                    .Select(p => Path.GetFileName(p))
                : lazer?.Names ?? packed.Keys;
            foreach (var name in names)
            {
                token.ThrowIfCancellationRequested();
                if (name.Contains('/') || !name.EndsWith(".osb", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals(main, StringComparison.OrdinalIgnoreCase))
                {
                    fallback = name;
                    break;
                }
                if (name.Equals(alt, StringComparison.OrdinalIgnoreCase)) fallback = name;
                single = name;
                count++;
            }
            // Unsubmitted and renamed sets often have an arbitrary single .osb.
            // Never merge several different shared scripts from the same folder.
            string? selected = fallback ?? (count == 1 ? single : null);
            if (selected == null) return default;
            return Read(selected, limit, ref limit, token) ?? [];
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return default; }

        static string Clean(string text) =>
            new(text.Where(c => !char.IsControl(c) && !"<>:\"/\\|?*".Contains(c)).ToArray());
    }

    public StoryVideo[] OpenVideos(Storyboard board, TrackFiles temporary, string audioPath, CancellationToken token)
    {
        var paths = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (audioPath.Length != 0 && chart.Metadata.Format == ChartFormat.OsuMania &&
            LibraryPaths.RelativeName(chart.Metadata.AudioName) is { } audio && BgaMedia.IsVideo(audio))
            paths[audio] = audioPath;
        var clips = new List<StoryVideo>();
        long budget = 1024L << 20;
        foreach (var video in board.Videos)
        {
            token.ThrowIfCancellationRequested();
            if (LibraryPaths.RelativeName(video.Path) is not { } name) continue;
            if (!paths.TryGetValue(name, out var path))
            {
                if (paths.Count >= BgaMedia.MaxVideoPaths) continue;
                paths[name] = path = OpenVideo(video, temporary, token, ref budget);
            }
            if (path != null) clips.Add(video with { Path = path });
        }
        return clips.ToArray();
    }

    private (ZipArchiveEntry? Member, string? Path, long Length) VideoSource(string name)
    {
        if (!BgaMedia.IsVideo(name)) return default;
        var (member, path) = Resolve(name);
        long length = member?.Length ?? (path == null ? 0 : new FileInfo(path).Length);
        return length is > 0 and <= 512L << 20 ? (member, path, length) : default;
    }

    public bool HasVideo(string name)
    {
        try { return VideoSource(name).Length > 0; }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return false; }
    }

    private string? OpenVideo(StoryVideo video, TrackFiles temporary, CancellationToken token, ref long budget)
    {
        try
        {
            var (member, path, length) = VideoSource(video.Path);
            if (length == 0 || length > budget) return null;
            budget -= length;
            if (chart.Source == ChartSource.Local) return path;
            using var stream = member?.Open() ?? File.OpenRead(path!);
            return temporary.Copy(stream, length, video.Path, token);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return null; }
    }

    public byte[]?[] ReadImages(Storyboard board, CancellationToken token)
    {
        var result = new byte[]?[board.Images.Length];
        long bytes = 128L << 20, pixels = 64L << 20;
        for (int i = 0; i < result.Length && bytes > 0 && pixels > 0; i++)
        {
            token.ThrowIfCancellationRequested();
            if (LibraryPaths.RelativeName(board.Images[i]) is not { } name) continue;
            try
            {
                byte[]? data = null;
                if (Path.HasExtension(name))
                {
                    if (Array.Exists(Extensions, ext => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) ||
                        board.Bga != null && name.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                        data = Read(name, 16L << 20, ref bytes, token);
                }
                else
                {
                    foreach (string ext in Extensions)
                        if ((data = Read(name + ext, 16L << 20, ref bytes, token)) != null) break;
                }
                if (data == null) continue;
                var (w, h) = RasterHeader.Size(data, allowGif: board.Bga != null);
                long size = (long)w * h;
                if (w is <= 0 or > 16384 || h is <= 0 or > 16384 || size > (16L << 20) || size > pixels)
                    continue;
                pixels -= size;
                result[i] = data;
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { /* A missing frame is transparent. */ }
        }
        return result;
    }

    private byte[]? Read(string name, long limit, ref long budget, CancellationToken token)
    {
        var (member, path) = Resolve(name);
        if (member == null && path == null) return null;
        long size = member?.Length ?? new FileInfo(path!).Length;
        if (size <= 0 || size > limit || size > budget) return null;
        budget -= size;
        using var stream = member?.Open() ?? File.OpenRead(path!);
        var bytes = new byte[size];
        for (int pos = 0; pos < bytes.Length; pos += 65536)
        {
            token.ThrowIfCancellationRequested();
            stream.ReadExactly(bytes.AsSpan(pos, Math.Min(65536, bytes.Length - pos)));
        }
        return bytes;
    }
}
