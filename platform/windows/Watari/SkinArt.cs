using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Windows.Watari;

// Watari art points at either a sheet rectangle, a generated shape or a composition.
internal sealed record Picture(string Name, int Width, int Height, int Density = 1, int? File = null,
    object? Crop = null, float Turn = 0, bool Flip = false, object? Parts = null, string? Shape = null,
    int[]? Colour = null)
{
    public float Aspect() => (float)Height / Width;
    public float Units() => (float)Height / Density;
    public Picture Flipped() => this with { Flip = !Flip };

    // With centre-anchored notes a short cap meets the body at its midpoint.
    // Bottom-anchored formats need the same box as the tap to put it there.
    public Picture CenterIn(Picture tap)
    {
        int height = (int)Math.Round(Width * tap.Aspect());
        if (height <= Height) return this;
        return new(Name, Width, height, Density, Parts: new
        {
            Width, height, layers = new[] { new { art = this, x = 0, y = (height - Height) / 2f, Width, Height } }
        });
    }
}

internal sealed record Strip(Picture[] Frames, float Ms)
{
    public Picture First() => Frames[0];
    public Strip Flipped() => new(Frames.Select(image => image.Flipped()).ToArray(), Ms);
    public static Strip Still(Picture image) => new([image], 0);
}

// Sample with the same frame/cell selectors as the live field. Dynamic scripts never
// run during export. For layered actors capture the authored initial/pressed poses.
internal sealed class SkinArt(PreparedSkin skin, ConversionHost host)
{
    private readonly Dictionary<int, int> handles = new();
    private int samples;

    public static int[] Rgba(uint colour) => [(int)(colour >> 24), (int)(colour >> 16 & 255),
        (int)(colour >> 8 & 255), (int)(colour & 255)];

    private static bool Coloured(Sprite sprite) => sprite.BeatColors || sprite.Layers?.Any(Coloured) == true;

    public Strip[] Notes(Sprite? sprite, Strip[] fallback) => sprite == null ? fallback :
        Enumerable.Range(0, Coloured(sprite) ? 9 : 1).Select(i => Frames(sprite, i) ?? fallback.FirstOrDefault()
            ?? throw new InvalidDataException("issue.skin.export_notes")).ToArray();

    public Strip? Frames(Sprite? sprite, int beat = 0, ActorEvent trigger = ActorEvent.Init)
    {
        if (sprite == null) return null;
        int cells = sprite.BeatColors ? (sprite.Rows > 1 ? sprite.Columns : 1) : sprite.Columns * sprite.Rows;
        int count = sprite.Snap ? 1 : Math.Max(sprite.Frames.Length, sprite.Animation?.Cells.Length ?? cells);
        count = Math.Clamp(count, 1, 240);
        float ms = sprite.Animation is { Ends.Length: > 0 } a ? (float)(a.Ends[^1] * 1000 / count)
            : 1000 / (sprite.Fps > 0 ? sprite.Fps : 8);
        var frames = new List<Picture>();
        for (int i = 0; i < count; i++)
            if (Frame(sprite, beat, (i + .001) * ms / 1000, trigger) is { } image) frames.Add(image);
        return frames.Count == 0 ? null : new(frames.ToArray(), ms);
    }

    public Picture? First(Sprite? sprite, bool pressed = false) => sprite == null ? null :
        Frame(sprite, 0, 0, pressed ? ActorEvent.Press : ActorEvent.Init, sprite.Columns == 2 && skin.Mode.Centered
            ? pressed ? 1 : 0 : null);

    private Picture? Frame(Sprite sprite, int beat, double time, ActorEvent trigger, int? cell = null)
    {
        if (++samples > 16384) throw new InvalidDataException("issue.skin.resource_size");
        if (sprite.Model != null) return null;
        var pose = sprite.Commands == null ? ActorPose.Identity :
            ActorPose.Sample(sprite.Commands, time, 0, trigger, time);
        Picture image;
        if (sprite.Layers is { Length: > 0 } layers)
        {
            var items = layers.Select(s => Frame(s, beat, time, trigger, cell)).OfType<Picture>().ToArray();
            if (items.Length == 0) return null;
            int w = items[0].Width, h = items[0].Height;
            image = new("layers", w, h, items[0].Density, Parts: new
            {
                width = w, height = h,
                layers = items.Select(art => new { art, x = 0, y = 0, width = w, height = h })
            });
        }
        else if (sprite.Quad) image = new("quad", 64, 64, Shape: "fill", Colour: Rgba(0xffffffff));
        else
        {
            if (sprite.Frames.Length == 0 || sprite.Columns < 1 || sprite.Rows < 1) return null;
            int index = sprite.ImageAt(time, beat, true);
            if (!skin.Images.TryGetValue(index, out var pixels)) return null;
            if (!handles.TryGetValue(index, out int id)) handles[index] = id = host.AddSheet(pixels);
            int frame = sprite.CellAt(time, beat, true, pose.State ?? cell);
            int w = Math.Max(1, pixels.Width / sprite.Columns), h = Math.Max(1, pixels.Height / sprite.Rows);
            var crop = sprite.Columns * sprite.Rows == 1 ? null : new
            {
                x = frame % sprite.Columns * w, y = frame / sprite.Columns * h
            };
            image = new($"sheet-{index}", w, h, sprite.HiDpi ? 2 : 1, id, crop);
        }
        image = image with { Turn = sprite.Rotation + pose.Rotation.Z, Flip = sprite.Flip };
        if (pose.Tint == System.Numerics.Vector4.One && pose.Scale == System.Numerics.Vector2.One &&
            pose.Offset == System.Numerics.Vector2.Zero) return image;

        static int Channel(float value) => (int)Math.Clamp(Math.Round(value * 255), 0, 255);
        var tint = new[] { Channel(pose.Tint.X), Channel(pose.Tint.Y), Channel(pose.Tint.Z), Channel(pose.Tint.W) };
        float width = image.Width * pose.Scale.X, height = image.Height * pose.Scale.Y;
        float x = (image.Width - width) / 2 + pose.Offset.X * image.Width / 64;
        float y = (image.Height - height) / 2 + pose.Offset.Y * image.Width / 64;
        return new("pose", image.Width, image.Height, image.Density, Parts: new
        {
            image.Width, image.Height, layers = new[] { new { art = image, x, y, width, height, tint } }
        });
    }
}
