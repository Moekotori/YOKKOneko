using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace YokkoNeko.Import.Skins;

// A V2 skin.yml may name a gameplay pack. Ignore its screen layouts and artwork.
internal static class QuaverMetadata
{
    public static (string Name, string Author) Read(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml)) return ("", "");
        string name = "", author = "";
        try
        {
            var parser = new Parser(new StringReader(yaml));
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();
            parser.Consume<MappingStart>();
            while (!parser.TryConsume<MappingEnd>(out _))
            {
                string key = parser.Consume<Scalar>().Value;
                if (key.Equals("FormatVersion", StringComparison.OrdinalIgnoreCase))
                {
                    if (parser.Consume<Scalar>().Value.Trim() is not ("" or "2")) return ("", "");
                }
                else if (key.Equals("Metadata", StringComparison.OrdinalIgnoreCase) && parser.TryConsume<MappingStart>(out _))
                {
                    while (!parser.TryConsume<MappingEnd>(out _))
                    {
                        string field = parser.Consume<Scalar>().Value;
                        if (!parser.TryConsume<Scalar>(out var value))
                        {
                            parser.SkipThisAndNestedEvents();
                            continue;
                        }
                        if (value.Value.Length > 1024) continue;
                        if (field.Equals("Name", StringComparison.OrdinalIgnoreCase)) name = value.Value.Trim();
                        if (field.Equals("Author", StringComparison.OrdinalIgnoreCase)) author = value.Value.Trim();
                    }
                }
                else parser.SkipThisAndNestedEvents();
            }
        }
        catch (YamlException) { return ("", ""); }
        return (name, author);
    }
}
