using System.IO.Compression;
using SkiaSharp;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Windows.Watari;

static SkinPixels Decode(byte[] bytes)
{
    using var image = SKImage.FromEncodedData(bytes) ?? throw new InvalidDataException("Cannot decode test image");
    using var bitmap = new SKBitmap(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
    if (!image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0))
        throw new InvalidDataException("Cannot read test image");
    return new(image.Width, image.Height, [bitmap.Bytes]);
}

var folder = Directory.CreateTempSubdirectory("yokko-convert-");
try
{
    string? samples = args is ["--samples", var pathForSamples] ? pathForSamples : null;
    if (samples != null) Directory.CreateDirectory(samples);
    ExportSafety.Check(folder.FullName, Decode);
    var store = new SkinStore(folder.FullName, Decode, converter: new SkinConverter());
    ExportSafety.CheckDamagedImport(store, folder.FullName);
    var session = new SkinSession(store);
    session.Open(default);
    var cases = store.NoteThemes.SelectMany(theme => theme.Keys.Select(keys => (theme, keys))).ToList();
    if (samples == null)
        foreach (var input in args)
        {
            var id = Guid.NewGuid();
            File.Copy(input, Path.Combine(folder.FullName, $"{id:N}.skin"));
            var original = store.List().Single(info => info.Id == id);
            cases.Add((original, original.Keys.Contains(4) ? 4 : 7));
        }
    foreach (var (info, keys) in cases)
    {
        session.SwitchMode(keys, default);
        var original = session.Select(info.Id, default).Skin;
        SkinInfo? quaver = null;
        foreach (string ext in new[] { ".osk", ".qs", ".zip", ".msz", ".msp" })
        {
            string name = $"{(info.Format == "YOKKO" ? info.Name : "Local")} {keys}K{ext}";
            string path = Path.Combine(folder.FullName, name);
            Console.Write($"{name} ");
            session.ExportCurrent(info.Id, keys, path, default);
            using (var zip = ZipFile.OpenRead(path))
            {
                string manifest = ext switch
                {
                    ".msz" => $"script-key-{keys}K.mui",
                    ".msp" => "info.asm",
                    ".zip" => "metrics.ini",
                    _ => "skin.ini"
                };
                if (!zip.Entries.Any(e => e.Name.Equals(manifest, StringComparison.OrdinalIgnoreCase)))
                    throw new Exception($"Missing {manifest}");
                int sounds = zip.Entries.Count(e => Path.GetExtension(e.Name).ToLowerInvariant() is ".wav" or ".ogg" or ".mp3");
                if (ext == ".osk" && original.Mania != null)
                {
                    using var source = ZipFile.OpenRead(Path.Combine(folder.FullName, $"{info.Id:N}.skin"));
                    foreach (var sample in source.Entries.Where(e => e.FullName.StartsWith("sounds/")))
                    {
                        // Older local packages can also contain retired menu-only sounds.
                        if (!SkinSoundBank.Names.Contains(Path.GetFileNameWithoutExtension(sample.Name))) continue;
                        using var before = sample.Open();
                        var entry = zip.GetEntry(sample.Name) ?? throw new Exception("Missing sound");
                        using var after = entry.Open();
                        var data = new byte[sample.Length];
                        before.ReadExactly(data);
                        var actual = new byte[entry.Length];
                        after.ReadExactly(actual);
                        if (!data.AsSpan().SequenceEqual(actual)) throw new Exception("Changed sound");
                    }
                }
                Console.Write($"{zip.Entries.Count} entries, {sounds} sounds ");
            }
            var item = store.Install(path, null, default).Installed ?? throw new Exception("Missing imported skin");
            if (ext == ".qs") quaver = item;
            var copy = store.Prepare(item.Id, keys, default);
            if (info.Format == "YOKKO")
            {
                if (item.Name != info.Name || item.Author != "YOKKO")
                    throw new Exception($"Attribution lost in {name}: {item.Name} / {item.Author}");
                Artwork.Check(original, copy, name);
            }
            Console.WriteLine($"({item.Format}) {copy.Images.Count} images, {copy.Mode.Ratings?.Count(r => r != null) ?? 0} ratings");
            if (copy.Mode.Lanes.Any(l => l.Tap == null || l.Head == null || l.Body == null || l.Key == null))
                throw new Exception($"Lost gameplay art for {name}");
            if (!item.Keys.SequenceEqual([keys]) || store.Restore().Selected != info.Id)
                throw new Exception("Export leaked another mode or changed selection");
            if (samples != null) File.Copy(path, Path.Combine(samples, name));
        }
        if (info == store.NoteThemes[2] && keys == 4)
        {
            Artwork.CheckUpscroll(store, folder.FullName, Path.Combine(folder.FullName, $"{info.Name} 4K.osk"));
            var source = quaver!;
            foreach (string ext in new[] { ".zip", ".osk", ".msz", ".msp", ".qs" })
            {
                session.Select(source.Id, default);
                string path = Path.Combine(folder.FullName, "chain" + ext);
                session.ExportCurrent(source.Id, keys, path, default);
                source = store.Install(path, null, default).Installed ?? throw new Exception("Lost skin in chain");
                Artwork.Check(original, store.Prepare(source.Id, keys, default), $"Chain {ext}");
            }
        }
    }
}
finally { folder.Delete(true); }
