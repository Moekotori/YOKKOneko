using System.IO.Compression;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

public static class SkinBatch
{
    // Ignore ZIP timestamps and source paths. Include the complete configuration,
    // every image and sound so edits with the same skin name remain separate.
    internal static string Contents(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        return string.Join('|', zip.Entries.Select(e => $"{e.FullName}:{e.Length}:{e.Crc32:X8}"));
    }

    public static SkinImportReport Install(SkinStore store, IEnumerable<string> paths, CancellationToken token)
        => InstallEntries(store, paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(p => (p, (string?)null)), token);

    public static SkinImportReport InstallEntries(SkinStore store, IEnumerable<(string Path, string? Preset)> entries,
        CancellationToken token)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        int added = 0, duplicates = 0;
        foreach (var info in store.List())
        {
            token.ThrowIfCancellationRequested();
            known.Add(Contents(store.Package(info.Id)));
        }

        void Import(string path, string? configuration)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var (item, choices) = store.Install(path, configuration, token);
                if (item == null)
                {
                    // A lazer skin can itself contain multiple presets.
                    foreach (var choice in choices) Import(path, choice.Id);
                    return;
                }
                if (known.Add(Contents(store.Package(item.Id)))) added++;
                else
                {
                    store.Remove(item.Id);
                    duplicates++;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                or NotSupportedException or ArgumentException)
            {
                errors.Add(Core.Issue.With("issue.file", $"{Path.GetFileName(path)} {configuration}".TrimEnd(),
                    Runtime.FailureReason.Describe(ex)));
            }
        }

        foreach (var (path, preset) in entries)
            Import(path, preset);
        return new(added, duplicates, errors.ToArray());
    }
}
