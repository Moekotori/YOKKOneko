using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Skins;

// Some skins put the rounded end inside a very tall body and supply a blank
// cap. Measure that leading gap once, without retaining the decoded image.
public sealed class ManiaHoldPadding
{
    private readonly float[] gaps;

    internal ManiaHoldPadding(SkinMode mode, Dictionary<int, SkinPixels> images, CancellationToken token)
    {
        gaps = new float[mode.Keys];
        var rows = new Dictionary<int, int>();
        int FirstRow(int id)
        {
            if (!rows.TryGetValue(id, out int row))
                rows[id] = row = FirstVisibleRow(images[id], token);
            return row;
        }

        for (int i = 0; i < mode.Keys; i++)
        {
            var lane = mode.Lanes[i];
            if (lane.BodyStyle != 3 || lane.Body is not { Frames: [int body], Columns: 1, Rows: 1 } sprite ||
                sprite.Flip != mode.UpsideDown || lane.Tail is not { Frames: [int cap] } ||
                FirstRow(cap) >= 0 || FirstRow(body) is not > 0) continue;
            gaps[i] = (float)FirstRow(body) / images[body].Width;
        }
    }

    private static int FirstVisibleRow(SkinPixels image, CancellationToken token)
    {
        int row = 0, stride = image.Width * 4;
        foreach (var strip in image.Strips)
        {
            token.ThrowIfCancellationRequested();
            for (int p = 3; p < strip.Length; p += 4)
                if (strip[p] >= 16) return row + p / stride;
            row += strip.Length / stride;
        }
        return -1;
    }

    public bool HasGap(int lane) => gaps[lane] > 0;

    // Reveal up to a quarter-column beyond the head before gradually restoring
    // the original padding. The visible end always travels towards the head.
    public float Skip(int lane, float unit, float headHeight, float span)
    {
        float gap = gaps[lane] * unit;
        return Math.Clamp(gap - (span - headHeight / 2 - unit * .25f) * .5f, 0, gap);
    }
}
