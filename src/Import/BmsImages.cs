using System.Numerics;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

// Each BGA channel replaces only its own previous frame, including on a blank definition.
internal sealed class BmsImages
{
    private readonly Dictionary<string, int> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<StorySprite> sprites = [];
    private readonly List<StoryVideo> videos = [];
    private readonly Dictionary<int, (double Start, int Image, string? Movie)> active = [];

    public void Add(int channel, double at, string? path)
    {
        Close(channel, at);
        if (string.IsNullOrWhiteSpace(path) || sprites.Count + videos.Count >= 32768) return;
        if (Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".m4v" or ".mov" or ".avi" or
            ".wmv" or ".asf" or ".mkv" or ".webm" or ".mpg" or ".mpeg" or ".flv" or ".ogv")
        {
            if (channel != 6) active[channel] = (at, -1, path);
            return;
        }
        if (!images.TryGetValue(path, out int image))
        {
            if (images.Count >= 4096) return;
            images[path] = image = images.Count;
        }
        active[channel] = (at, image, null);
    }

    public Storyboard? Build(double end)
    {
        Close(4, end);
        Close(7, end);
        Close(6, end);
        return sprites.Count == 0 && videos.Count == 0 ? null : new Storyboard(false, images.Keys.ToArray(), sprites, -1, 0,
            videos.OrderBy(v => v.StartMs).ToArray()) { FitToStage = true };
    }

    private void Close(int channel, double end)
    {
        if (!active.Remove(channel, out var frame) || end <= frame.Start) return;
        if (frame.Movie != null)
        {
            videos.Add(new(frame.Movie, frame.Start, end, channel == 7));
            return;
        }
        if (channel == 6)
        {
            var flash = new StorySequence([new(StoryProperty.Alpha, 0, 0, 350, Vector3.One, Vector3.One)]);
            var trigger = new StoryTrigger(frame.Start, Math.BitDecrement(end), StoryEvent.Miss, 0, 0, 0, 0, 0, flash);
            sprites.Add(new(StoryLayer.Foreground, new(.5f, .5f), new(320, 240), [frame.Image], 0, false, null, [trigger]));
            return;
        }
        var sequence = new StorySequence([new(StoryProperty.Alpha, 0, frame.Start, Math.BitDecrement(end), Vector3.One, Vector3.One)]);
        sprites.Add(new(channel == 4 ? StoryLayer.Background : StoryLayer.Foreground,
            new(.5f, .5f), new(320, 240), [frame.Image], 0, false, sequence, []));
    }
}
