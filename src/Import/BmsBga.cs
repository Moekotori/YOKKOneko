using System.Globalization;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

// Numeric channel IDs are kept as written by BmsDocument. The alphanumeric
// extensions are outside the ranges reserved for notes, landmines and SC.
internal sealed class BmsBga
{
    private const int Layer2 = 121, Alpha = 122, Argb = 126;
    public const int KeyChannel = 131;
    private readonly BmsDocument doc;
    private readonly BmsKeyAnimations keyAnimations;
    private readonly BmsImages images;
    private readonly bool overlayPoor, hidePoor, underlay;
    private readonly record struct Asset(string? Name, BgaRegion? Region = null, int? Key = null, byte Alpha = 255);
    private readonly Dictionary<int, Asset> assets = [];

    public static int ExtendedChannel(char a, char b) => (char.ToUpperInvariant(a), char.ToUpperInvariant(b)) switch
    {
        ('0', >= 'A' and <= 'E') => Layer2 + char.ToUpperInvariant(b) - 'A',
        ('A', >= '1' and <= '4') => Argb + b - '1',
        ('A', '5') => KeyChannel,
        _ => 0
    };

    public static bool IsChannel(int channel) => channel is 4 or 5 or 6 or 7 or KeyChannel or >= Layer2 and < Argb + 4;

    public BmsBga(BmsDocument doc, Func<string, string?>? resolve, BmsLayout layout, bool pms)
    {
        this.doc = doc;
        string? mode = doc.Headers.GetValueOrDefault("POORBGA");
        overlayPoor = mode == "1";
        hidePoor = mode == "2";
        images = new(resolve, overlayPoor);
        keyAnimations = new(doc, layout, pms, KeyFrame);
        if (doc.Headers.GetValueOrDefault("VIDEOFILE") is { } video)
        {
            double? rate = ChartReader.BmsPositive(doc.Headers.GetValueOrDefault("VIDEOF/S"));
            int.TryParse(doc.Headers.GetValueOrDefault("VIDEODLY"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int first);
            byte.TryParse(doc.Headers.GetValueOrDefault("VIDEOCOLORS"), out byte depth);
            images.Add(BgaPlane.Underlay, 0, video, playback: new(
                FrameRate: rate is > 0 and <= 1000 ? rate.Value : 0, FirstFrame: Math.Max(0, first)),
                depth: depth is 8 or 15 or 16 or 24 or 32 ? depth : (byte)16);
            underlay = images.HasUnderlay;
        }
        if (!underlay && doc.Headers.GetValueOrDefault("MOVIE") is { } movie)
            images.Add(BgaPlane.Base, 0, movie, playback: new(HoldLast: true));
        if (!hidePoor && AssetFor(doc.Pack("00")) is { Name: not null } poor) Set(BgaPlane.Poor, 0, poor);
    }

    private BgaCue KeyFrame(int id, byte alpha, int key)
    {
        var asset = AssetFor(id);
        return new(0, BgaPlane.Key, images.Picture(asset.Name), asset.Region, key, alpha);
    }

    public Storyboard? Build() => images.Build(keyAnimations.Bindings);

    public void Add(int channel, double at, int id)
    {
        if (channel == KeyChannel)
        {
            keyAnimations.Bind(at, id);
            return;
        }
        if (channel == 5)
        {
            if (double.TryParse(doc.Lookup("SEEK", id), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out double position) && position is >= 0 and <= 86_400_000) images.Seek(at, position);
            return;
        }
        if (channel >= Alpha)
        {
            var plane = ((channel - Alpha) % 4) switch
            {
                0 => BgaPlane.Base, 1 => BgaPlane.Layer, 2 => BgaPlane.Layer2, _ => BgaPlane.Poor
            };
            if (channel >= Argb)
            {
                if (doc.Lookup("ARGB", id) is { } text && Colour(text, out byte alpha, out int key))
                    images.Style(plane, at, alpha, key);
            }
            else
            {
                Span<char> pair = [(char)(id >> 8), (char)(id & 255)];
                if (byte.TryParse(pair, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte alpha))
                    images.Style(plane, at, alpha, null);
            }
            return;
        }
        if (channel == 6 && hidePoor) return;
        Set(channel switch { 4 => BgaPlane.Base, 6 => BgaPlane.Poor, 7 => BgaPlane.Layer, _ => BgaPlane.Layer2 },
            at, AssetFor(id));
    }

    private void Set(BgaPlane plane, double at, Asset asset)
    {
        bool keyed = underlay || plane is BgaPlane.Layer or BgaPlane.Layer2 || plane == BgaPlane.Poor && overlayPoor;
        images.Add(plane, at, asset.Name, asset.Region, asset.Key ?? (keyed ? 0 : null), asset.Alpha,
            blank: asset.Name == null && plane == BgaPlane.Base && !underlay);
    }

    private Asset AssetFor(int id)
    {
        if (assets.TryGetValue(id, out var cached)) return cached;
        string? sized = doc.Lookup("@BGA", id);
        var region = sized ?? doc.Lookup("BGA", id);
        if (region == null) return assets[id] = Bitmap(id);
        // A crop refers to a BMP definition, even when it reuses its own ID.
        // Never recursively follow aliases in a chart.
        Span<Range> parts = stackalloc Range[8];
        var fields = region.AsSpan();
        if (fields.SplitAny(parts, " \t,\u3000", StringSplitOptions.RemoveEmptyEntries) < 7) return assets[id] = default;
        var source = fields[parts[0]];
        int target = doc.Pack(source);
        if (source.Length == 1 && char.IsAsciiLetterOrDigit(source[0]))
            target = doc.Pack(['0', source[0]]);
        else if (source.Length > 2 && int.TryParse(source, NumberStyles.None, CultureInfo.InvariantCulture,
                     out int number) && number < 1296)
        {
            const string digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            target = doc.Pack([digits[number / 36], digits[number % 36]]);
        }
        Span<int> p = stackalloc int[6];
        for (int i = 0; i < p.Length; i++)
            if (!int.TryParse(fields[parts[i + 1]], NumberStyles.Integer, CultureInfo.InvariantCulture, out p[i]) ||
                p[i] is < -65536 or > 65536) return assets[id] = default;
        int w = sized == null ? p[2] - p[0] : p[2], h = sized == null ? p[3] - p[1] : p[3];
        if (target < 0 || w <= 0 || h <= 0) return assets[id] = default;
        return assets[id] = Bitmap(target) with { Region = new BgaRegion(p[0], p[1], w, h, p[4], p[5]) };
    }

    private Asset Bitmap(int id)
    {
        if (doc.Lookup("EXBMP", id) is { } extended)
        {
            int gap = extended.AsSpan().IndexOfAny(' ', '\t');
            if (gap > 0 && Colour(extended.AsSpan(0, gap), out byte opacity, out int key))
                return new(extended[gap..].Trim().Trim('"'), null, key, opacity);
        }
        return new(doc.Lookup("BMP", id));
    }

    internal static bool Colour(ReadOnlySpan<char> text, out byte alpha, out int key)
    {
        alpha = 0;
        key = 0;
        Span<Range> parts = stackalloc Range[5];
        if (text.SplitAny(parts, ", \t", StringSplitOptions.RemoveEmptyEntries) != 4) return false;
        for (int i = 0; i < 4; i++)
        {
            if (!byte.TryParse(text[parts[i]], NumberStyles.None, CultureInfo.InvariantCulture, out byte component))
                return false;
            if (i == 0) alpha = component;
            else key = (key << 8) | component;
        }
        return true;
    }
}
