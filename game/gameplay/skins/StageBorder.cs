using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// Keep a small occupancy mask, including artwork separated from the bezel
// by transparent pixels. Columns run outwards from the lanes on both sides.
internal sealed class StageBorder
{
    private const int Rows = 64, Columns = 128;
    private readonly UInt128[] ink = new UInt128[Rows];

    public StageBorder(Sprite sprite, bool left, Dictionary<int, SkinPixels> images)
    {
        if (sprite is not { Columns: 1, Rows: 1, Rotation: 0, Layers: null, Commands: null,
                Model: null, ScriptSlot: null, Quad: false } || sprite.Frames.Length > 32)
        {
            // Unknown transforms are not proof that a side is transparent.
            Array.Fill(ink, UInt128.MaxValue);
            return;
        }
        foreach (int id in sprite.Frames)
        {
            if (!images.TryGetValue(id, out var image))
            {
                Array.Fill(ink, UInt128.MaxValue);
                return;
            }
            int stride = image.Width * 4, strip = image.Strips[0].Length / stride;
            for (int i = 0; i < Rows; i++)
            {
                int y = (2 * i + 1) * image.Height / (2 * Rows);
                var pixels = image.Strips[y / strip].AsSpan(y % strip * stride, stride);
                UInt128 mask = 0;
                for (int j = 0; j < Columns; j++)
                {
                    int x = (2 * j + 1) * image.Width / (2 * Columns);
                    if (left) x = image.Width - x - 1;
                    if (pixels[4 * x + 3] >= 88) mask |= UInt128.One << j;
                }
                int index = sprite.Flip ? Rows - 1 - i : i;
                ink[index] |= mask;
            }
        }
    }

    // Reproject the same mask when the field is moved, cropped or scaled.
    public readonly record struct Projection(StageBorder? Mask, float Origin, float Height, float Width)
    {
        // Moving the top past the start of a clear row can open a new slot.
        // Always try the preferred centre first, then nearby row boundaries.
        public int Centers(Span<float> centers, float target, float height, float screen)
        {
            if (Mask == null) return 0;
            centers[0] = target;
            int count = 1;
            float radius = Math.Min(184, screen * .18f);
            for (int i = 0; i <= Rows; i++)
            {
                float y = Origin + i * Height / Rows + height / 2 + 1;
                if (Math.Abs(y - target) <= radius && y >= height / 2 + 3 && y <= screen - height / 2 - 3)
                    centers[count++] = y;
            }
            return count;
        }

        public int Gaps(Span<Vector2> gaps, float y, float height, float room) =>
            Mask?.Gaps(gaps, (y - height / 2 - Origin) / Height, (y + height / 2 - Origin) / Height,
                Width, room) ?? 0;
    }

    // A slot can end before a detached illustration or start beyond it.
    // Yield distances from the stage edge, in HUD coordinates.
    private int Gaps(Span<Vector2> gaps, float top, float bottom, float width, float room)
    {
        const float padding = 14;
        UInt128 mask = 0;
        int limit = Math.Min(Rows, (int)Math.Ceiling(bottom * Rows));
        for (int y = Math.Max(0, (int)Math.Floor(top * Rows)); y < limit; y++)
            mask |= ink[y];
        int count = 0;
        float start = 0, unit = width / Columns;
        while (mask != 0 && start < room)
        {
            int first = (int)UInt128.TrailingZeroCount(mask);
            float end = Math.Min(room, first * unit - padding);
            if (end > start) gaps[count++] = new(start, end);
            if (end == room) return count;
            int last = first + (int)UInt128.TrailingZeroCount(~(mask >> first));
            start = last * unit + padding;
            if (last == Columns) break;
            mask &= UInt128.MaxValue << last;
        }
        if (room > start) gaps[count++] = new(start, room);
        return count;
    }

    public const int MaxGaps = Columns / 2 + 1;
    public const int MaxCenters = Rows + 2;
}
