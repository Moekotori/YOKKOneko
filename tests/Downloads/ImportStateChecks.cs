using YokkoNeko.Core;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Downloads;

internal static class ImportStateChecks
{
    public static async Task Run(string directory, byte[] package)
    {
        var store = new DownloadedCharts(directory);
        var offer = new ChartOffer(ChartFormat.OsuMania, "Test", "", "", "",
            [new("test", new("https://example.org/test.osz"))], null);
        var roots = Enumerable.Range(0, LibrarySources.Limit).Select(i => Path.Combine(directory, $"root-{i}")).ToArray();
        var full = new LibrarySources(roots, LibrarySources.All, "original");
        full.Save(directory);
        string path = Path.Combine(directory, "sources.json");
        int transfers = 0;
        Task<SavedChart> Install() => store.InstallAsync(offer, output =>
        {
            transfers++;
            return output.WriteAsync(package).AsTask();
        }, () => { }, default);
        async Task Rejected(string reason)
        {
            byte[] before = File.ReadAllBytes(path);
            try { await Install(); throw new Exception("Missing " + reason); }
            catch (DownloadException e) when (e.Message == reason) { }
            if (transfers != 0 || !before.SequenceEqual(File.ReadAllBytes(path)) || store.Contains(offer))
                throw new Exception("Modified the profile or downloaded despite " + reason);
        }
        await Rejected("library_full");
        File.WriteAllText(path, "{broken");
        await Rejected("import_failed");

        full.Remove(0).Save(directory);
        var first = await Install();
        string folder = DownloadedCharts.Folder(directory);
        var state = LibrarySources.Read(directory);
        if (state.Roots.Length != LibrarySources.Limit || !state.Roots.Contains(folder) ||
            state.Active != LibrarySources.All || state.Focus != first.Identity)
            throw new Exception("Last available source was not registered");
        if (!(await Install()).Existing) throw new Exception("Could not reuse at source capacity");
        state.Remove(Array.IndexOf(state.Roots, folder)).Save(directory);
        var reinstalled = await Install();
        var restored = LibrarySources.Read(directory);
        if (!reinstalled.Existing || transfers != 1 || !restored.Roots.Contains(folder) || restored.Active != LibrarySources.All)
            throw new Exception("Could not re-register without another download");
        Console.WriteLine("Import state: source limit, malformed profile, existing source and local re-registration passed.");
    }
}
