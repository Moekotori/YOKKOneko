namespace YokkoNeko.Core.Storyboards;

// Draw order is shared by stills and movies, regardless of their declaration order.
public enum BgaPlane : byte { Underlay, Base, Layer, Layer2, Key, Poor }

public readonly record struct BgaRegion(int X, int Y, int Width, int Height, int Left, int Top)
{
    public const int Canvas = 256;

    // Clip both rectangles together. A negative source origin moves the destination
    // inwards, and an off-stage destination removes the same pixels from the source.
    public BgaRegion Clip(int width, int height)
    {
        int dx = Math.Max(0, Math.Max(-X, -Left)), dy = Math.Max(0, Math.Max(-Y, -Top));
        int w = Math.Min(Width, Math.Min(width - X, Canvas - Left)) - dx;
        int h = Math.Min(Height, Math.Min(height - Y, Canvas - Top)) - dy;
        return w <= 0 || h <= 0 ? default : new(X + dx, Y + dy, w, h, Left + dx, Top + dy);
    }
}

// Non-negative image IDs address the shared texture table. A colour key is 0xRRGGBB,
// with null preserving the file's alpha (including opaque black in bmson).
public readonly record struct BgaCue(double At, BgaPlane Plane, int Image, BgaRegion? Region = null,
    int? ColourKey = null, byte Opacity = 255)
{
    public const int Clear = -1, Movie = -2, Black = -3;
    // Opacity and colour changes do not restart an animated image.
    public double OriginMs { get; init; } = At;
    public byte ColourDepth { get; init; }
}

public sealed class BgaTimeline
{
    public const int PlaneCount = (int)BgaPlane.Poor + 1;
    public const int PoorDurationMs = 350;
    private readonly BgaCue[][] tracks = new BgaCue[PlaneCount][];
    public bool OverlayPoor { get; }
    public bool HasPoor => tracks[(int)BgaPlane.Poor].Length != 0;
    internal BgaKeyMap? Keys { get; private set; }
    public double LastChange { get; }

    public BgaTimeline(IEnumerable<BgaCue> cues, bool overlayPoor, IReadOnlyCollection<BgaBinding>? bindings = null)
    {
        OverlayPoor = overlayPoor;
        if (bindings is { Count: > 0 }) Keys = new(bindings);
        var planes = cues.ToLookup(c => c.Plane);
        for (int i = 0; i < tracks.Length; i++)
        {
            var track = tracks[i] = planes[(BgaPlane)i].OrderBy(c => c.At).ToArray();
            if (track.Length != 0 && i != (int)BgaPlane.Poor)
                LastChange = Math.Max(LastChange, track[^1].At);
        }
    }

    internal BgaTimeline Remap(int[] lanes)
    {
        var copy = (BgaTimeline)MemberwiseClone();
        copy.Keys = Keys?.Remap(lanes);
        return copy;
    }

    // A POOR flash uses the asset selected at the instant of the miss, even if
    // the next POOR assignment arrives while the flash is still on screen.
    internal int Select(double ms, double miss, BgaCue? key, Span<BgaCue> result)
    {
        int count = 0;
        for (int i = 0; i < tracks.Length; i++)
        {
            if (i == (int)BgaPlane.Key && key.HasValue) result[count++] = key.Value;
            var track = tracks[i];
            if (track.Length == 0) continue;
            bool poor = i == (int)BgaPlane.Poor;
            if (poor && (ms < miss || ms - miss >= PoorDurationMs)) continue;
            double at = poor ? miss : ms;
            int lo = 0, hi = track.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (track[mid].At <= at) lo = mid + 1;
                else hi = mid;
            }
            if (lo > 0 && track[lo - 1].Image != BgaCue.Clear) result[count++] = track[lo - 1];
        }
        return count;
    }
}
