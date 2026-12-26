using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Read scalars from skin.yml without resolving YAML tags, aliases or host file paths.
internal sealed class QuaverMenus(QuaverArt art)
{
    private readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
    private int nodes;
    private const string Main = "Screens.Main.", Actions = Main + "Actions.", Selection = "Screens.Selection.",
        Row = Selection + "Mapset.", Results = "Screens.Results.", Navigation = "Shared.Navigation.", Player = "Shared.MusicPlayer.";

    public static MenuTheme? Read(string yaml, QuaverArt art, out string name, out string author)
    {
        name = author = "";
        if (string.IsNullOrWhiteSpace(yaml)) return null;
        var v = new QuaverMenus(art);
        try
        {
            var parser = new Parser(new StringReader(yaml));
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();
            v.Parse(parser, "", 0);
            if (v.Value("FormatVersion") is not ("" or "2")) return null;
        }
        catch (Exception e) when (e is YamlException or InvalidDataException) { return null; }
        name = v.Value("Metadata.Name");
        author = v.Value("Metadata.Author");
        if (!v.values.Keys.Any(k => k.StartsWith("Screens.", StringComparison.OrdinalIgnoreCase) ||
            k.StartsWith("Shared.", StringComparison.OrdinalIgnoreCase))) return null;
        var map = v.Value(Selection + "Background.Type").Equals("MapBackground", StringComparison.OrdinalIgnoreCase)
            || v.Value(Selection + "UseMapBackground").Equals("true", StringComparison.OrdinalIgnoreCase);
        return new(v.Background(Main), map ? null : v.Background(Selection), v.Background(Results),
            v.Image(Main + "Logo.Image") ?? v.Image(Navigation + "Logo.Image"),
            v.Number(Main + "Logo.Scale", 1, .2f, 2),
            v.Color(Actions + "AccentColor") ?? v.Color("Shared.Brand.AccentColor"),
            v.Color(Actions + "TextColor") ?? v.Color(Navigation + "Button.ForegroundColor"),
            v.Color(Actions + "Color") ?? v.Color(Navigation + "Button.BackgroundColor"),
            v.Color(Actions + "HoverColor"), v.Number(Actions + "CornerRadius", 8, 0, 48),
            v.Color(Row + "BackgroundColor"), v.Color(Row + "SelectedBackgroundColor"),
            v.Color(Row + "TextColor"), v.Color(Row + "SecondaryTextColor"), v.Color(Row + "SelectedLeftBorderColor"),
            v.Color(Results + "Title.Color"), map ? v.Number(Selection + "Background.MapBackgroundBrightness", 15, 0, 100) / 100 : null,
            new(v.Image(Player + "Icons.Previous"), v.Image(Player + "Icons.Play"), v.Image(Player + "Icons.Pause"),
                v.Image(Player + "Icons.Next"), v.Color(Player + "TitleColor"), v.Color(Player + "ArtistColor"),
                v.Color(Player + "ForegroundColor"))) { Pages = QuaverPages.Read(v.values, v.Color) };
    }

    private void Parse(IParser parser, string path, int depth)
    {
        if (depth > 16 || ++nodes > 8192 || path.Length > 512) throw new InvalidDataException();
        if (parser.TryConsume<MappingStart>(out _))
        {
            while (!parser.TryConsume<MappingEnd>(out _))
            {
                string key = parser.Consume<Scalar>().Value.Replace("_", "").Replace("-", "");
                Parse(parser, path + key + ".", depth + 1);
            }
        }
        else if (parser.TryConsume<SequenceStart>(out _))
        {
            int n = 0;
            while (!parser.TryConsume<SequenceEnd>(out _)) Parse(parser, path + n++ + ".", depth + 1);
        }
        else if (parser.TryConsume<Scalar>(out var scalar))
        {
            if (scalar.Value.Length <= 1024) values[path.TrimEnd('.')] = scalar.Value.Trim();
        }
        else throw new InvalidDataException();
    }

    private string Value(string path) => values.GetValueOrDefault(path, "");
    private float Number(string key, float fallback, float min, float max) =>
        float.TryParse(Value(key), CultureInfo.InvariantCulture, out float n) && float.IsFinite(n)
            ? Math.Clamp(n, min, max) : fallback;

    private uint? Color(string key)
    {
        string text = Value(key).TrimStart('#');
        if (text.Length == 6) text += "FF";
        return text.Length == 8 && uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint color)
            ? color : null;
    }

    private Sprite? Image(string key)
    {
        string path = Value(key).Replace('\\', '/');
        if (path.StartsWith("./")) path = path[2..];
        if (path.Length == 0 || path.Contains(':') || path.Split('/').Any(part => part is "" or "." or "..")) return null;
        return art.Get(Path.ChangeExtension(path, null));
    }

    private MenuBackdrop? Background(string screen)
    {
        string bg = screen + "Background.", gradient = bg + "Gradient.";
        string type = Value(bg + "Type").ToLowerInvariant();
        var image = type is "image" or "" ? Image(bg + "Image.Path") : null;
        List<MenuStop> stops = [];
        if (type == "gradient")
            for (int i = 0; i < 32; i++)
            {
                string key = gradient + "Stops." + i + ".";
                if (Color(key + "Color") is uint color) stops.Add(new(Number(key + "Position", 0, 0, 1), color));
            }
        if (stops.Count == 0 && image == null && Color(bg + "SolidColor") is uint solid) stops.Add(new(0, solid));
        if (stops.Count == 0 && image == null) return null;
        return new(image, Value(bg + "Image.Fit").ToLowerInvariant(), stops.OrderBy(s => s.Position).ToArray(),
            Number(gradient + "AngleDegrees", 0, -360, 360), Value(gradient + "Type").ToLowerInvariant() == "radial",
            Number(gradient + "RadialOrigin.X", .5f, 0, 1), Number(gradient + "RadialOrigin.Y", .5f, 0, 1),
            Number(gradient + "RadialRadius", 1, .01f, 100));
    }
}
