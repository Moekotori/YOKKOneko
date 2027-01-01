using YokkoNeko.Core.Editing;
using YokkoNeko.Library;
using YokkoNeko.Library.Editing;

internal static class DraftChecks
{
    public static async Task Run()
    {
        static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("draft " + label);
        }
        var folder = Directory.CreateTempSubdirectory("neko-edit-");
        string source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
        try
        {
            var audio = Path.Combine(source, "waterfall.ogg");
            foreach (int keys in new[] { 4, 7 })
            {
                using var file = DraftProject.New(folder.FullName, audio, keys, 120, "Song");
                var draft = file.Draft;
                Check(draft.Edit(keys - 1, 3, 19) && !draft.Edit(keys - 1, 4, 6), "hold overlap");
                draft.Configure("Mix", "Tester", "Lane", 120, 0, 4, 1);
                Check(draft.Page().Notes.Single().Start == 375, "visible hold");
                Check(draft.Edit(0, 2, 2) && draft.Count == 2, "tap");
                draft.Undo();
                Check(draft.Count == 1 && draft.CanRedo, "undo");
                draft.Redo();
                Check(draft.Count == 2 && draft.Page().Notes.Length == 2, "redo");
                var snapshot = draft.Capture();
                file.Save(snapshot);
                using var reopened = DraftProject.New(folder.FullName, audio, keys, 149, "Wrong");
                Check(reopened.Restored && reopened.Draft.Measure == 1 &&
                    reopened.Draft.Capture().Notes.SequenceEqual(snapshot.Notes), "restored");
                var path = file.Export(folder.FullName, snapshot);
                var indexed = (await ChartScanner.ScanAsync(path)).Charts.Single();
                using var play = PlayFiles.Open(indexed, default);
                Check(play.Chart.Keys == keys && play.Chart.Count == 2 && play.Chart.Lane(keys-1)[0].EndMs == 2375
                    && indexed.Metadata is { Title: "Mix", HoldCount: 1 }, "pack playback");
                using var edit = DraftProject.Edit(folder.FullName, indexed, default);
                Check(edit.Draft.Count == 2 && edit.Draft.Keys == keys && File.Exists(edit.AudioPath), "edit external");
                Check(file.Export(folder.FullName, snapshot) != path, "no overwrite");
            }
            var original = (await ChartScanner.ScanAsync(Path.Combine(source, "blue_signal_7k.osu"))).Charts.Single();
            using (var silent = DraftProject.Edit(folder.FullName, original with { Audio = null }, default))
            {
                var exported = silent.Export(folder.FullName, silent.Draft.Capture());
                var saved = (await ChartScanner.ScanAsync(exported)).Charts.Single();
                using var opened = PlayFiles.Open(saved, default);
                Check(saved.Metadata.AudioName == "virtual" && saved.Audio == null &&
                    opened.VirtualDurationMs == silent.VirtualDurationMs, "virtual timeline survives draft export");
            }
            using var external = DraftProject.Edit(folder.FullName, original, default);
            Check(external.Draft.Count == original.Metadata.NoteCount, "external import");
            var unsnapped = new ChartDraft(new(4,"a","b","c",120,0,[new(0,111,111)]));
            Check(unsnapped.Edit(0,1,1) && unsnapped.Count == 0, "edit off-grid source note");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("4K / 7K draft, undo, reopen, export and load checks passed");
    }
}
