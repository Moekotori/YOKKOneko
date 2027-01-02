using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

internal sealed class SkinTextures : IDisposable
{
    private sealed record Sheet(int Width, int Height, int Across, ImageTexture[] Parts, bool Seamless)
    {
        // Preview pairs share GPU images, while actor state and model viewers remain independent.
        public int Owners = 1;
    }
    private readonly Dictionary<int, Sheet> sheets = new();
    private NoteModelView[] models = [];
    public double Beats { get; set; }
    public ManiaDisplay? Mania { get; private set; }
    public ActorPlayback? Playback { get; private set; }
    public ActorSignals? Signals { get; private set; }

    public void Upload(PreparedSkin skin, Node? owner = null, SkinTextures? reference = null)
    {
        Dispose();
        Mania = skin.Mania;
        if (skin.CreateActorUpdate != null && skin.Mode.Scripts is { } scripts)
        {
            Playback = new(scripts.Slots, skin.CreateActorUpdate);
            Signals = new(Playback);
        }
        if (reference != null)
        {
            foreach (var (id, sheet) in reference.sheets)
            {
                sheets.Add(id, sheet);
                sheet.Owners++;
            }
        }
        else UploadImages(skin);
        if (owner != null && skin.Mode.Models is { Length: > 0 } meshes)
            models = meshes.Select(m => new NoteModelView(owner, m, id =>
                sheets.TryGetValue(id, out var sheet) && sheet.Parts.Length == 1 ? sheet.Parts[0] : null)).ToArray();
    }

    private void UploadImages(PreparedSkin skin)
    {
        foreach (var (id, pixels) in skin.Images)
        {
            int across = (pixels.Width + 4095) / 4096;
            var parts = new ImageTexture[pixels.Strips.Length * across];
            sheets.Add(id, new(pixels.Width, pixels.Height, across, parts,
                parts.Length == 1 && HoldTiles.Seamless(pixels)));
            for (int i = 0; i < pixels.Strips.Length; i++)
            {
                byte[] data = pixels.Strips[i];
                using var image = Image.CreateFromData(pixels.Width, data.Length / pixels.Width / 4,
                    false, Image.Format.Rgba8, data);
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

    public float LegacyHeight(Sprite sprite) => sprite.Layers is { Length: > 0 } layers ? LegacyHeight(layers[0]) :
        sprite.Model != null || sprite.Quad ? 40 : sheets[sprite.Frames[0]].Height / (sprite.HiDpi ? 3.2f : 1.6f) / sprite.Rows;
    public float LegacyWidth(Sprite sprite) => sprite.Layers is { Length: > 0 } layers ? LegacyWidth(layers[0]) :
        sprite.Model != null || sprite.Quad ? 40 : sheets[sprite.Frames[0]].Width / (sprite.HiDpi ? 3.2f : 1.6f) / sprite.Columns;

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

    public Texture2D? Single(Sprite? sprite)
    {
        if (sprite == null || !sheets.TryGetValue(sprite.Frames[0], out var sheet)
            || sheet.Parts.Length != 1 || sheet.Width <= 2 || sheet.Height <= 2) return null;
        return sheet.Parts[0];
    }

    public float Aspect(Sprite sprite)
    {
        if (sprite.Layers is { Length: > 0 } layers) return Aspect(layers[0]);
        if (sprite.Model != null || sprite.Quad) return 1;
        var sheet = sheets[sprite.Frames[0]];
        return (float)sheet.Height * sprite.Columns / (sheet.Width * sprite.Rows);
    }

    public bool TryRepeatBody(CanvasItem canvas, Sprite sprite, Rect2 rect, double time, int beat,
        float tile, float phase, Color tint)
    {
        if (sprite is not { Columns: 1, Rows: 1, Rotation: 0, Layers: null, Commands: null,
            Model: null, ScriptSlot: null, Quad: false }) return false;
        var sheet = sheets[sprite.ImageAt(time, beat, true)];
        if (!sheet.Seamless) return false;
        HoldTiles.Draw(canvas, sheet.Parts[0], rect, tile, phase, sprite.Flip, sheet.Width, sheet.Height, tint);
        return true;
    }

    public void Draw(CanvasItem canvas, Sprite sprite, Rect2 rect, double time, int beat = 0,
        float start = 0, float end = 1, Color? tint = null, int? cell = null, float endX = 1,
        bool loop = true, bool mirror = false, bool flipY = false,
        ActorEvent trigger = ActorEvent.Init, double age = 0, float rotation = 0)
    {
        if (endX <= 0 || rect.Size.X <= 0) return;
        if (sprite.Layers != null || sprite.Commands != null || sprite.Model != null || sprite.ScriptSlot != null || sprite.Quad)
            new ActorPainter(this, models, canvas, time, beat, start, end, endX, loop, trigger, age)
                .Draw(sprite, rect, tint, cell, mirror, flipY);
        else DrawImage(canvas, sprite, rect, time, beat, start, end, tint, cell, endX, loop, mirror, flipY, sprite.Rotation + rotation);
    }

    // Source interval is relative to one atlas cell. Split only where a GPU texture ends.
    internal void DrawImage(CanvasItem canvas, Sprite sprite, Rect2 rect, double time, int beat,
        float start, float end, Color? tint, int? cell, float endX, bool loop, bool mirror, bool flipY, float rotation, int? state = null)
    {
        var sheet = sheets[sprite.ImageAt(time, beat, loop)];
        int index = state.HasValue ? Math.Clamp(state.Value, 0, sprite.Columns * sprite.Rows - 1) :
            sprite.CellAt(time, beat, loop, cell);
        int column = index % sprite.Columns, row = index / sprite.Columns;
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
        bool transform = flip || rotation != 0 || mirror;
        if (transform)
        {
            canvas.DrawSetTransform(rect.GetCenter(), Mathf.DegToRad(rotation),
                new Vector2(mirror ? -1 : 1, flip ? -1 : 1));
            rect.Position = -rect.Size / 2;
        }
        float left = column * width, right = left + width * endX;
        if (sheet.Parts.Length == 1 && from >= 0 && to <= sheet.Height && right <= sheet.Width)
        {
            canvas.DrawTextureRectRegion(sheet.Parts[0], rect, new Rect2(left, from, right - left, to - from),
                tint ?? Colors.White);
        }
        else DrawTiles(canvas, sheet, rect, left, right, from, to, tint ?? Colors.White);
        if (transform) canvas.DrawSetTransform(Vector2.Zero);
    }

    private static void DrawTiles(CanvasItem canvas, Sheet sheet, Rect2 rect, float left, float right,
        float from, float to, Color tint)
    {
        int stride = sheet.Parts[0].GetHeight();
        float scale = rect.Size.Y / (to - from);
        float horizontal = rect.Size.X / (right - left);
        for (int i = (int)(from / stride); i * sheet.Across < sheet.Parts.Length && i * stride < to; i++)
        {
            float top = Math.Max(from, i * stride), bottom = Math.Min(to, (i + 1) * stride);
            for (int j = (int)(left / 4096); j < sheet.Across && j * 4096 < right; j++)
            {
                float startX = Math.Max(left, j * 4096), endOfTile = Math.Min(right, (j + 1) * 4096);
                var dest = new Rect2(rect.Position.X + (startX - left) * horizontal, rect.Position.Y + (top - from) * scale,
                    (endOfTile - startX) * horizontal, (bottom - top) * scale);
                canvas.DrawTextureRectRegion(sheet.Parts[i * sheet.Across + j], dest,
                    new Rect2(startX - j * 4096, top - i * stride, endOfTile - startX, bottom - top), tint);
            }
        }
    }

    public void Dispose()
    {
        Mania = null;
        Playback?.Dispose();
        Playback = null;
        Signals = null;
        foreach (var view in models) view.Dispose();
        models = [];
        foreach (var sheet in sheets.Values)
            if (--sheet.Owners == 0)
                foreach (var texture in sheet.Parts) texture?.Dispose();
        sheets.Clear();
    }
}
