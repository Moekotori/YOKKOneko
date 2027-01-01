namespace YokkoNeko.Runtime.Skins;

public readonly record struct ManiaPanel(float Width, float Center, float Height);

// Some scorebar backgrounds include two separate right-aligned counters.
// Accept only two compact, well-separated bands touching the right edge.
public sealed record ManiaPanels(float Right, ManiaPanel Score, ManiaPanel Accuracy)
{
    internal static ManiaPanels? Find(SkinPixels image, bool hd)
    {
        int density = hd ? 2 : 1, width = image.Width / density;
        if (width < 1000 || image.Height < 700 * density) return null;
        var data = image.Strips[0];
        bool Ink(int x, int y) => data[(y * image.Width + x) * density * 4 + 3] >= 20;
        int row = 0;
        ManiaPanel Read(bool lower)
        {
            while (row < 160 && !Ink(width - 24, row)) row++;
            int start = row;
            while (row < 160 && Ink(width - 24, row)) row++;
            int height = row - start;
            if (row == 160 || height is < 20 or > 72) return default;
            int y = start + (lower ? height * 2 / 3 : height / 2);
            int x = width - 2;
            while (x > width - 380 && Ink(x, y)) x--;
            int span = width - x;
            if (span is < 64 or >= 380) return default;
            return new(span - 24, y, height * (lower ? .45f : .68f));
        }
        var score = Read(false);
        var accuracy = Read(true);
        if (score.Width < 84 || accuracy.Width <= 0 || accuracy.Width > score.Width) return null;
        return new(width - 10, score, accuracy);
    }
}
