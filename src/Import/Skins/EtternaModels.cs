using System.Globalization;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class EtternaModels(SkinSource source, EtternaLayers layers, Func<string, Sprite?> image)
{
    private readonly List<SkinModel> models = [];
    private readonly Dictionary<string, Sprite?> cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> text = new(StringComparer.OrdinalIgnoreCase);
    private int remaining = 24576;
    public SkinModel[]? Snapshot() => models.Count == 0 ? null : models.ToArray();

    private string Read(string name, string extension = ".txt")
    {
        string relative = name.Trim().Replace('\\', '/');
        if (relative.StartsWith("./")) relative = relative[2..];
        if (relative.Length == 0 || relative.Contains(':') || relative.Split('/').Any(p => p is "" or ".." or ".")) return "";
        string? file = layers.Files.FirstOrDefault(f => f.Equals(relative, StringComparison.OrdinalIgnoreCase) ||
            f.EndsWith("/" + relative, StringComparison.OrdinalIgnoreCase));
        if (file == null || !file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) return "";
        if (!text.TryGetValue(file, out var value)) text[file] = value = source.IndexedText(file);
        return value;
    }

    public Sprite? Load(string mesh, string? materials, string? bones)
    {
        if (mesh.Length > 768 || materials?.Length > 768 || bones?.Length > 768) return null;
        string key = $"{mesh}\n{materials}\n{bones}";
        if (cache.TryGetValue(key, out var sprite)) return sprite;
        if (cache.Count >= 32 || models.Count >= 16) return null;
        cache[key] = null;
        try
        {
            var geometry = new Lines(Read(mesh));
            int count = geometry.Section("Meshes", 64);
            if (count == 0) return null;
            var palette = Materials(new(Read(materials ?? mesh)));
            var skeleton = Bones(new(Read(bones ?? mesh)), out float duration);
            List<ModelPart> parts = [];
            for (int i = 0; i < count; i++)
            {
                int material = int.Parse(geometry.Next().Split(' ')[^1], CultureInfo.InvariantCulture);
                int vertices = geometry.Count(16384);
                var points = geometry.Rows(vertices, 6, 1);
                int normals = geometry.Count(16384);
                var directions = geometry.Rows(normals, 3);
                int triangles = geometry.Count(Math.Min(8192, remaining));
                remaining -= triangles;
                int[] indices = new int[triangles * 6];
                for (int t = 0; t < triangles; t++)
                {
                    var fields = geometry.Fields();
                    for (int k = 0; k < 3; k++)
                    {
                        int v = int.Parse(fields[1 + k], CultureInfo.InvariantCulture);
                        int n = int.Parse(fields[4 + k], CultureInfo.InvariantCulture);
                        if ((uint)v >= vertices) throw new InvalidDataException("issue.skin.model");
                        indices[t * 6 + k * 2] = v;
                        indices[t * 6 + k * 2 + 1] = (uint)n < normals ? n : -1;
                    }
                }
                var color = (uint)material < palette.Length ? palette[material] : (null, new float[] { 1, 1, 1, 1 });
                if (triangles > 0) parts.Add(new(points, directions, indices, color.Item1, color.Item2));
            }
            if (parts.Count == 0) return null;
            int id = models.Count;
            models.Add(new(parts.ToArray(), skeleton, duration));
            return cache[key] = new Sprite(parts.SelectMany(p => p.Texture?.Images ?? []).Distinct().ToArray())
                { Model = id };
        }
        catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException or InvalidDataException)
        {
            return null;
        }
    }

    private (ModelTexture?, float[])[] Materials(Lines lines)
    {
        var colors = new (ModelTexture?, float[])[lines.Section("Materials", 64)];
        for (int i = 0; i < colors.Length; i++)
        {
            lines.Next(); // name
            lines.Next(); // ambient
            var rgba = lines.Rows(1, 4);
            lines.Next(); // specular
            lines.Next(); // emission
            lines.Next(); // shininess
            lines.Next(); // transparency is already present in the diffuse alpha
            string texture = lines.Next().Trim('"').Replace('\\', '/');
            lines.Next(); // alpha map
            colors[i] = (Texture(texture), rgba);
        }
        return colors;
    }

    private ModelTexture? Texture(string path)
    {
        int? Find(string file) => image(Path.GetFileNameWithoutExtension(file.Replace('\\', '/')))?.Frames[0];
        if (path.Length == 0) return null;
        if (!path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
            return Find(path) is int id ? new([id], null, [0], [0], 0, 0) : null;
        var section = IniSection.Parse(Read(path, ".ini")).FirstOrDefault(s => s.Name == "animatedtexture");
        if (section == null) return null;
        float N(string key) => section.Number(key, 0, -128, 128);
        List<int> frames = [];
        List<float> x = [], y = [];
        List<(int, double)> delays = [];
        for (int i = 0; i < 256; i++)
        {
            string suffix = i.ToString("D4", CultureInfo.InvariantCulture);
            if (Find(section.Value("Frame" + suffix).Trim('"')) is not int frame) break;
            frames.Add(frame);
            x.Add(N("TexOffsetX") + N("TranslateX" + suffix));
            y.Add(N("TexOffsetY") + N("TranslateY" + suffix));
            delays.Add((i, section.Number("Delay" + suffix, .125f, .001f, 600)));
        }
        return frames.Count == 0 ? null : new(frames.ToArray(), EtternaAnimation.Build(delays, true),
            x.ToArray(), y.ToArray(), N("TexVelocityX"), N("TexVelocityY"));
    }

    private static ModelBone[] Bones(Lines lines, out float duration)
    {
        var result = new ModelBone[lines.Section("Bones", 128)];
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        duration = 0;
        for (int i = 0; i < result.Length; i++)
        {
            string name = lines.Next(), parent = lines.Next();
            var rest = lines.Rows(1, 6, 1);
            var pos = lines.Rows(lines.Count(1024), 4);
            var rot = lines.Rows(lines.Count(1024), 4);
            if (pos.Length > 0) duration = Math.Max(duration, pos[^4]);
            if (rot.Length > 0) duration = Math.Max(duration, rot[^4]);
            result[i] = new(named.GetValueOrDefault(parent, -1), rest, pos, rot);
            named[name] = i;
        }
        return result;
    }

    private sealed class Lines(string text)
    {
        private readonly StringReader reader = new(text);
        public string Next() => reader.ReadLine()?.Trim() ?? throw new InvalidDataException("issue.skin.model");
        public string[] Fields() => Next().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        private static int Parse(string s, int maximum) =>
            int.TryParse(s, out int count) && count >= 0 && count <= maximum ? count : throw new InvalidDataException("issue.skin.model");
        public int Count(int maximum) => Parse(Next(), maximum);
        public int Section(string name, int maximum)
        {
            while (reader.ReadLine() is { } line)
                if (line.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))
                    return Parse(line[(name.Length + 1)..], maximum);
            return 0;
        }
        public float[] Rows(int count, int stride, int skip = 0)
        {
            var result = new float[count * stride];
            for (int i = 0; i < count; i++)
            {
                var fields = Fields();
                for (int j = 0; j < stride; j++)
                {
                    float v = float.Parse(fields[skip + j], CultureInfo.InvariantCulture);
                    if (!(Math.Abs(v) <= 1e6f)) throw new InvalidDataException("issue.skin.model");
                    result[i * stride + j] = v;
                }
            }
            return result;
        }
    }
}
