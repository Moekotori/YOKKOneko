using System.IO.Compression;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

// A loose sabun can borrow samples from one unambiguous edition of its work.
// Never replace chart bytes, merge partial banks or write to the user's folders.
internal sealed class BmsSampleBank : IDisposable
{
    private readonly FileStream? file;
    private readonly ZipArchive? archive;
    public IndexedChart Source { get; }
    public PlayAssets Assets { get; }

    private BmsSampleBank(IndexedChart chart, LibraryFile location, CancellationToken token)
    {
        Source = chart with { File = location, Source = location.Entry == null ? ChartSource.Local : ChartSource.Archive };
        try
        {
            if (location.Entry != null)
            {
                file = File.OpenRead(location.Path);
                archive = ChartArchive.Open(file, location, token);
            }
            Assets = new PlayAssets(Source, archive, token);
        }
        catch { Dispose(); throw; }
    }

    private static LibraryFile Folder(LibraryFile file) => file.Entry == null
        ? new(Path.GetDirectoryName(file.Path)!)
        : file with { Entry = ChartArchive.Folder(file.Entry.Replace('\\', '/')) };

    private static string Work(string title)
    {
        title = title.Trim();
        while (title.Length > 0 && title[^1] is ']' or '】' or ')')
        {
            int cut = title.LastIndexOf(title[^1] switch { ']' => '[', '】' => '【', _ => '(' });
            if (cut <= 0) break;
            title = title[..cut].TrimEnd();
        }
        return title;
    }

    public static void Link(IndexedChart[] charts, CancellationToken token)
    {
        var works = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            var m = charts[i].Metadata;
            if (m.Format != ChartFormat.Bms || m.Artist is "" or "Unknown" || m.Title is "" or "Untitled") continue;
            string key = m.Artist.Trim() + "\0" + Work(m.Title);
            if (!works.TryGetValue(key, out var ids)) works[key] = ids = [];
            ids.Add(i);
        }
        foreach (var ids in works.Values)
        {
            if (ids.Count < 2) continue;
            token.ThrowIfCancellationRequested();
            var banks = ids.Select(i => charts[i].File).DistinctBy(Folder).Take(17).ToArray();
            if (banks.Length is < 2 or > 16) continue;
            foreach (int i in ids) charts[i] = charts[i] with { BmsBanks = banks };
        }
    }

    public static BmsSampleBank? Find(IndexedChart chart, string[] samples, CancellationToken token)
    {
        if (chart.BmsBanks == null || samples.Length == 0) return null;
        var own = Folder(chart.File);
        BmsSampleBank? match = null;
        try
        {
            foreach (var candidate in chart.BmsBanks)
            {
                token.ThrowIfCancellationRequested();
                if (Folder(candidate) == own) continue;
                BmsSampleBank? bank = null;
                try
                {
                    bank = new(chart, candidate, token);
                    if (!Complete(bank.Assets, samples, token)) continue;
                    if (match != null) return null;
                    match = bank;
                    bank = null;
                }
                catch (Exception e) when (ScanBuilder.FileError(e)) { }
                finally { bank?.Dispose(); }
            }
            var result = match;
            match = null;
            return result;
        }
        finally { match?.Dispose(); }
    }

    // Only referenced files are in ChartSamples. Apply the same size budget and
    // transcode aliases as playback, without decompressing every sample on a scan.
    internal static bool Complete(PlayAssets assets, string[] samples, CancellationToken token)
    {
        long budget = 256L << 20;
        bool checkedStream = false;
        foreach (var sample in samples)
        {
            token.ThrowIfCancellationRequested();
            bool found = false;
            foreach (var name in PlayFiles.SampleNames(sample, true))
            {
                var (member, path) = assets.Resolve(name);
                long length = member?.Length ?? (path == null ? 0 : new FileInfo(path).Length);
                if (length <= 0 || length > budget) continue;
                if (!checkedStream)
                {
                    using var input = member?.Open() ?? File.OpenRead(path!);
                    if (input.ReadByte() < 0) continue;
                    checkedStream = true;
                }
                budget -= length;
                found = true;
                break;
            }
            if (!found) return false;
        }
        return checkedStream;
    }

    public void Dispose()
    {
        archive?.Dispose();
        file?.Dispose();
    }
}
