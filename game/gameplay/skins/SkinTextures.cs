using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

internal sealed class SkinTextures : IDisposable
{
    private sealed record Sheet(int Width, int Height, int Across, ImageTexture[] Parts);
    private readonly Dictionary<int, Sheet> sheets = new();
    private readonly Dictionary<int, Rect2I> bounds = new();

    public void Upload(PreparedSkin skin)
    {
        Dispose();
        var ui = skin.Mode.Menus;
        var measure = (ui?.Selection() ?? []).Concat(ui?.Round() ?? []).OfType<Sprite>()
            .Select(s => s.Frames[0]).ToHashSet();
        foreach (var (id, pixels) in skin.Images)
        {
            int across = (pixels.Width + 4095) / 4096;
            var parts = new ImageTexture[pixels.Strips.Length * across];
            sheets.Add(id, new(pixels.Width, pixels.Height, across, parts));
            for (int i = 0; i < pixels.Strips.Length; i++)
            {
                byte[] data = pixels.Strips[i];
                using var image = Image.CreateFromData(pixels.Width, data.Length / pixels.Width / 4,
                    false, Image.Format.Rgba8, data);
                if (parts.Length == 1 && measure.Contains(id)) bounds[id] = image.GetUsedRect();
                if (across == 1) parts[i] = ImageTexture.CreateFromImage(image);
                else for (int j = 0; j < across; j++)
                {
                    int x = j * 4096;
                    using var region = image.GetRegion(new Rect2I(x, 0, Math.Min(pixels.Width - x, 4096), image.GetHeight()));
                    parts[i * across + j] = ImageTexture.CreateFromImage(region);
                }
            }
        }
    }

    public float LegacyHeight(Sprite sprite) => sheets[sprite.Frames[0]].Height / (sprite.HiDpi ? 3.2f : 1.6f);
    public float LegacyWidth(Sprite sprite) => sheets[sprite.Frames[0]].Width / (sprite.HiDpi ? 3.2f : 1.6f);

    // Only expose textures already resident for this key mode. Never open paths
    // supplied by a map against the filesystem or the original skin directory.
    public Dictionary<string, (ImageTexture Image, float Scale)> StorySprites(string[] names)
    {
        var result = new Dictionary<string, (ImageTexture, float)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, sheet) in sheets)
        {
            if ((uint)id >= names.Length || string.IsNullOrEmpty(names[id]) || sheet.Parts.Length != 1) continue;
            string name = names[id].Replace('\\', '/');
            int dot = name.LastIndexOf('.');
            string stem = dot > name.LastIndexOf('/') ? name[..dot] : name;
            bool hd = stem.EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
            var sprite = (sheet.Parts[0], hd ? .5f : 1);
            result.TryAdd(name, sprite);
            if (hd)
            {
                stem = stem[..^3];
                result.TryAdd(stem + name[(stem.Length + 3)..], sprite);
            }
            result.TryAdd(stem, sprite);
        }
        return result;
    }

    public Texture2D? Single(Sprite? sprite, bool trim = false)
    {
        if (sprite == null || !sheets.TryGetValue(sprite.Frames[0], out var sheet)
            || sheet.Parts.Length != 1 || sheet.Width <= 2 || sheet.Height <= 2) return null;
        if (bounds.TryGetValue(sprite.Frames[0], out var area))
        {
            if (!area.HasArea()) return null;
            if (trim) return new AtlasTexture { Atlas = sheet.Parts[0], Region = area };
        }
        return sheet.Parts[0];
    }

    public float Aspect(Sprite sprite)
    {
        var sheet = sheets[sprite.Frames[0]];
        return (float)sheet.Height * sprite.Columns / (sheet.Width * sprite.Rows);
    }

    // Source interval is relative to one atlas cell. Split only where a GPU texture ends.
    public void Draw(CanvasItem canvas, Sprite sprite, Rect2 rect, double time, int beat = 0,
        float start = 0, float end = 1, Color? tint = null, int? cell = null, float endX = 1,
        bool loop = true, bool mirror = false, bool flipY = false)
    {
        if (endX <= 0 || rect.Size.X <= 0) return;
        double elapsed = Math.Max(0, time) * sprite.Fps;
        int frame = (int)(loop ? elapsed % sprite.Frames.Length : Math.Min(elapsed, sprite.Frames.Length - 1));
        var sheet = sheets[sprite.Frames[frame]];
        int column = cell != null ? cell.Value % sprite.Columns :
            sprite.BeatColors && sprite.Rows == 1 ? beat % sprite.Columns :
            (int)(Math.Max(0, time) * 8 % sprite.Columns);
        int row = sprite.BeatColors ? beat % sprite.Rows : 0;
        if (sprite.Animation is { } timeline)
        {
            int index = Math.Clamp(timeline.Cell(time, loop), 0, sprite.Rows * sprite.Columns - 1);
            column = index % sprite.Columns;
            row = index / sprite.Columns;
        }
        float width = (float)sheet.Width / sprite.Columns, height = (float)sheet.Height / sprite.Rows;
        float from = height * (row + start), to = height * (row + end);
        if (end < start || rect.Size.Y <= 0) return;
        // A stretched hold may cover the entire field with a fraction of one
        // texel. Sample inside its own atlas cell even if the UVs round equal.
        if (to <= from)
        {
            from = Math.Clamp(MathF.Floor(from), row * height, row * height + Math.Max(0, height - 1));
            to = from + Math.Min(1, height);
        }
        bool flip = sprite.Flip ^ flipY;
        bool transform = flip || sprite.Rotation != 0 || mirror;
        if (transform)
        {
            canvas.DrawSetTransform(rect.GetCenter(), Mathf.DegToRad(sprite.Rotation),
                new Vector2(mirror ? -1 : 1, flip ? -1 : 1));
            rect.Position = -rect.Size / 2;
        }
        int stride = sheet.Parts[0].GetHeight();
        float left = column * width, right = left + width * endX;
        for (int i = (int)(from / stride); i * sheet.Across < sheet.Parts.Length && i * stride < to; i++)
        {
            float top = Math.Max(from, i * stride), bottom = Math.Min(to, (i + 1) * stride);
            float scale = rect.Size.Y / (to - from);
            float horizontal = rect.Size.X / (right - left);
            for (int j = (int)(left / 4096); j < sheet.Across && j * 4096 < right; j++)
            {
                float startX = Math.Max(left, j * 4096), endOfTile = Math.Min(right, (j + 1) * 4096);
                var dest = new Rect2(rect.Position.X + (startX - left) * horizontal, rect.Position.Y + (top - from) * scale,
                    (endOfTile - startX) * horizontal, (bottom - top) * scale);
                canvas.DrawTextureRectRegion(sheet.Parts[i * sheet.Across + j], dest,
                    new Rect2(startX - j * 4096, top - i * stride, endOfTile - startX, bottom - top), tint ?? Colors.White);
            }
        }
        if (transform) canvas.DrawSetTransform(Vector2.Zero);
    }

    public void Dispose()
    {
        foreach (var sheet in sheets.Values)
            foreach (var texture in sheet.Parts) texture?.Dispose();
        sheets.Clear();
        bounds.Clear();
    }
}
