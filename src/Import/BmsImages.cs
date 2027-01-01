using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

// BMS and bmson share one cut list. Style changes update a plane without
// interrupting its movie or allocating a storyboard sprite for every cell.
internal sealed class BmsImages(Func<string, string?>? resolve, bool overlayPoor = false)
{
    private readonly Dictionary<string, string?> resolved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> images = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<StoryVideo> videos = [];
    private readonly List<BgaCue> cues = [];
    private readonly StoryVideo?[] movies = new StoryVideo?[BgaTimeline.PlaneCount];
    private readonly BgaCue?[] current = new BgaCue?[BgaTimeline.PlaneCount];
    private readonly (byte? Alpha, int? Key)[] styles = new (byte?, int?)[BgaTimeline.PlaneCount];
    public bool HasUnderlay => current[(int)BgaPlane.Underlay] is { Image: not BgaCue.Clear };

    public void Add(BgaPlane plane, double at, string? path, BgaRegion? region = null, int? key = null,
        byte opacity = 255, bool blank = false, BgaPlayback playback = default, byte depth = 0)
    {
        if (!Valid(at)) return;
        path = Resolve(path);
        bool movie = path != null && BgaMedia.IsVideo(path);
        // DXEmu's MOVIE outranks stills on 04, but an explicit video cut takes precedence.
        if (!movie && movies[(int)plane] is { Playback.HoldLast: true }) return;
        Close(plane, at);
        int image = blank ? BgaCue.Black : BgaCue.Clear;
        if (path != null)
        {
            if (movie)
            {
                movies[(int)plane] = new(path, at, double.PositiveInfinity, plane) { Playback = playback };
                image = BgaCue.Movie;
            }
            else image = Register(path);
        }
        current[(int)plane] = new(at, plane, image, region, key, opacity) { ColourDepth = depth };
        Emit(plane, at);
    }

    public int Picture(string? name) => Resolve(name) is { } path && !BgaMedia.IsVideo(path)
        ? Register(path) : BgaCue.Clear;

    private int Register(string path)
    {
        if (images.TryGetValue(path, out int image)) return image;
        if (images.Count >= 4096) return BgaCue.Clear;
        return images[path] = images.Count;
    }

    private string? Resolve(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 4096) return null;
        if (resolve == null) return path;
        if (!resolved.TryGetValue(path, out string? found) && resolved.Count < 4352)
            resolved[path] = found = resolve(path);
        return found;
    }

    public void Seek(double at, double position)
    {
        if (!Valid(at)) return;
        var plane = movies[(int)BgaPlane.Base] != null ? BgaPlane.Base : BgaPlane.Underlay;
        if (movies[(int)plane] is not { } clip) return;
        Close(plane, at);
        movies[(int)plane] = clip with { StartMs = at, Playback = clip.Playback with { FirstFrame = 0, SeekMs = position } };
        Emit(plane, at);
    }

    public void Style(BgaPlane plane, double at, byte opacity, int? key)
    {
        if (!Valid(at)) return;
        ref var style = ref styles[(int)plane];
        style = (opacity, key ?? style.Key);
        Emit(plane, at);
    }

    private bool Valid(double at) => at is >= 0 and <= 86_400_000 && cues.Count < 250_000;

    private void Emit(BgaPlane plane, double at)
    {
        if (current[(int)plane] is not { } cue) return;
        var style = styles[(int)plane];
        cues.Add(cue with { At = at, Opacity = style.Alpha ?? cue.Opacity, ColourKey = style.Key ?? cue.ColourKey });
    }

    private void Close(BgaPlane plane, double at)
    {
        ref var movie = ref movies[(int)plane];
        if (movie is { } clip && at > clip.StartMs) videos.Add(clip with { EndMs = at });
        movie = null;
    }

    public Storyboard? Build(IReadOnlyCollection<BgaBinding>? bindings = null)
    {
        for (int i = 0; i < movies.Length; i++) Close((BgaPlane)i, double.PositiveInfinity);
        if (images.Count == 0 && videos.Count == 0) return null;
        return new Storyboard(false, images.Keys.ToArray(), [], -1, 0,
            videos.OrderBy(v => v.StartMs).ThenBy(v => v.Plane).ToArray(), new(cues, overlayPoor, bindings));
    }
}
