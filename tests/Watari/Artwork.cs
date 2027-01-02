using System.IO.Compression;
using YokkoNeko.Core.Skins;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

// Compare normalised silhouettes. File existence alone misses transparent or rotated notes.
internal static class Artwork
{
    public static void CheckUpscroll(SkinStore store, string folder, string pack)
    {
        // A directional tail catches applying the importer's vertical flip twice.
        string path = Path.Combine(folder, "up.osk");
        File.Copy(pack, path);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var entry = zip.GetEntry("skin.ini")!;
            string ini;
            using (var reader = new StreamReader(entry.Open())) ini = reader.ReadToEnd();
            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("skin.ini").Open());
            writer.Write(ini.Replace("UpsideDown: 0", "UpsideDown: 1")
                .Replace("NoteImage1T: 4k-end-1", "NoteImage1T: 4k-note-2"));
        }
        var input = store.Install(path, null, default).Installed!;
        var before = store.Prepare(input.Id, 4, default);
        string output = Path.Combine(folder, "up-again.osk");
        store.Export(input.Id, 4, default, output, default);
        var after = store.Prepare(store.Install(output, null, default).Installed!.Id, 4, default);
        if (!after.Mode.UpsideDown || !before.Mode.Lanes[1].Tap!.Flip ||
            !Mask(before, before.Mode.Lanes[1].Tail!).SequenceEqual(Mask(after, after.Mode.Lanes[1].Tail!)))
            throw new Exception("Upscroll tail orientation changed");
        Check(before, after, "up-again.osk");
    }

    public static void Check(PreparedSkin original, PreparedSkin converted, string target)
    {
        for (int i = 0; i < original.Mode.Lanes.Length; i++)
        {
            var lane = converted.Mode.Lanes[i];
            if (lane.Body == null || lane.Key == null || lane.Pressed == null || lane.Tail == null ||
                lane.Head == null || lane.Tap == null)
                throw new Exception($"{target}: lane {i} lost an image");
            foreach (var (part, sprite) in new[] { ("body", lane.Body), ("key", lane.Key), ("pressed", lane.Pressed),
                         ("tail", lane.Tail), ("head", lane.Head), ("tap", lane.Tap) })
                if (!sprite.Images().Any(id => converted.Images[id].Strips.Any(Visible)))
                    throw new Exception($"{target}: invisible {part} image {sprite.Images().First()} in lane {i}");
            var tap = original.Mode.Lanes[i].Tap!;
            var expected = Mask(original, tap);
            var actual = Mask(converted, lane.Tap);
            double difference = actual.Zip(expected, (a, b) => Math.Abs(a - b)).Average() / 255;
            if (difference > .065)
                throw new Exception($"{target}: lane {i} silhouette differs by {difference:P1}");
        }
    }

    private static bool Visible(byte[] bytes)
    {
        for (int i = 3; i < bytes.Length; i += 4)
            if (bytes[i] > 0) return true;
        return false;
    }

    private static byte[] Mask(PreparedSkin skin, Sprite sprite)
    {
        var image = skin.Images[sprite.Images().First()];
        var bytes = image.Strips.Length == 1 ? image.Strips[0] : image.Strips.SelectMany(part => part).ToArray();
        int w = image.Width / sprite.Columns, h = image.Height / sprite.Rows;
        double r = sprite.Rotation * Math.PI / 180;
        const int side = 40;
        var result = new byte[side * side];
        for (int i = 0; i < result.Length; i++)
        {
            double x = (i % side + .5) / side - .5, y = (i / side + .5) / side - .5;
            int u = (int)((x * Math.Cos(r) + y * Math.Sin(r) + .5) * w);
            int v = (int)((y * Math.Cos(r) - x * Math.Sin(r) + .5) * h);
            if (sprite.Flip) v = h - 1 - v;
            result[i] = bytes[(v * image.Width + u) * 4 + 3];
        }
        return result;
    }
}
